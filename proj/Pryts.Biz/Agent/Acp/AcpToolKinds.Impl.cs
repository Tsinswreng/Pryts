namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("{{nameof(AcpToolKinds)}} 的實現。")]
public static partial class AcpToolKinds {
	[Doc("""
	「分類 → 關鍵詞」對照表, 順序即優先級。

	*為何有先後*: 一個名字可能同時命中兩類, 例如 `readwrite` 同時含 read 與 write。
	寫入的語義比讀取強, 故寫入類必須排在讀取類前面; 先命中的就是答案。
	*匹配規則*: 先把名字切成小寫詞(以非英數字符分界、駝峰也拆), 再逐詞比對。
	四個字元以上的關鍵詞允許「相同／前綴／包含」; 更短的一律要求完全相等,
	免得 `run` 命中 `truncate`、`cat` 命中 `category`、`web` 命中 `webhook`。
	""")]
	static readonly (EAcpToolKind Kind, str[] Words)[] Rules = [
		(EAcpToolKind.Delete, ["delete", "remove", "unlink", "rmdir"]),
		(EAcpToolKind.Move, ["move", "rename", "relocate"]),
		(EAcpToolKind.Edit, ["write", "edit", "create", "patch", "mkdir", "touch", "append", "replace", "save", "truncate"]),
		(EAcpToolKind.Execute, ["execute", "exec", "shell", "bash", "command", "terminal", "run", "spawn", "test", "cmd"]),
		(EAcpToolKind.Search, ["search", "grep", "find", "glob", "query", "locate"]),
		(EAcpToolKind.Fetch, ["fetch", "http", "download", "curl", "web", "url"]),
		(EAcpToolKind.Think, ["think", "reason", "plan"]),
		(EAcpToolKind.Read, ["read", "cat", "view", "open", "list", "stat", "head", "tail"]),
	];

	[Doc("""
	模糊比對(前綴／包含)所需的最小關鍵詞長度; 更短的一律要求完全相等。

	*為何是四*: `run`、`cat`、`web` 這類三字詞若允許模糊比對,
	`runner`、`category`、`webhook` 都會被誤判; 四字詞的誤判面小得多。
	""")]
	const i32 MinContainsWordLength = 4;

	public static partial EAcpToolKind FromToolName(str? Name) {
		// 1: 空名字不必猜, 直接歸 Other。
		if (string.IsNullOrWhiteSpace(Name)) {
			return EAcpToolKind.Other;
		}
		// 2: 切成小寫詞: read_file / ReadFile / fs.read 都能拆出可比的詞。
		var Tokens = Tokenize(Name);
		// 3: 按表的順序找第一個命中的分類。
		foreach (var (Kind, Words) in Rules) {
			foreach (var Word in Words) {
				if (MatchesAnyToken(Tokens, Word)) {
					return Kind;
				}
			}
		}
		// 4: 認不出來就誠實回 Other, 不硬塞一個看起來合理的分類。
		return EAcpToolKind.Other;
	}

	[Doc("""
	把工具名切成小寫詞。

	*為何連駝峰也拆*: `ReadFile` 這種寫法在工具名裡很常見, 不拆就只能整串比對。

	#Prm[Name][工具名]
	#Rtn[小寫詞清單; 空段已略去]
	""")]
	static IList<str> Tokenize(str Name) {
		var R = new List<str>();
		var Cur = new System.Text.StringBuilder();
		foreach (var Ch in Name) {
			// 1: 非英數字一律是分隔符(底線、連線、點、空白都算)。
			if (!char.IsLetterOrDigit(Ch)) {
				Flush();
				continue;
			}
			// 2: 大寫字母開新詞, 但連續大寫(如 `HTTPGet`)不拆得太碎: 只在前面已有小寫時拆。
			if (char.IsUpper(Ch) && Cur.Length > 0 && char.IsLower(Cur[^1])) {
				Flush();
			}
			Cur.Append(char.ToLowerInvariant(Ch));
		}
		Flush();
		return R;

		// 3: 把目前累積的詞收進清單; 空的不收。
		void Flush() {
			if (Cur.Length == 0) {
				return;
			}
			R.Add(Cur.ToString());
			Cur.Clear();
		}
	}

	[Doc("""
	判斷關鍵詞是否命中任一詞。

	*為何短詞只比相等*: `run`、`cat`、`web` 這類三字詞若允許前綴或包含,
	`runner`、`category`、`webhook` 都會被誤判成工具分類, 而客戶端就會顯示錯的圖示。

	#Prm[Tokens][工具名切出的詞]
	#Prm[Word][關鍵詞, 小寫]
	#Rtn[命中為真]
	""")]
	static bool MatchesAnyToken(IList<str> Tokens, str Word) {
		// 1: 短關鍵詞只認完全相等。
		if (Word.Length < MinContainsWordLength) {
			foreach (var Token in Tokens) {
				if (Token == Word) {
					return true;
				}
			}
			return false;
		}
		foreach (var Token in Tokens) {
			// 2: 完全相等最可靠。
			if (Token == Word) {
				return true;
			}
			// 3: 前綴命中, 例如 `readfile` 對 `read`、`writefile` 對 `write`。
			if (Token.StartsWith(Word, StringComparison.Ordinal)) {
				return true;
			}
			// 4: 包含命中, 例如 `websearch` 對 `search`。
			if (Token.Contains(Word, StringComparison.Ordinal)) {
				return true;
			}
		}
		return false;
	}

	public static partial str ToWire(EAcpToolKind Kind) {
		// 1: 逐值對應協議常量; 新增分類時會落到 other, 客戶端仍能顯示。
		return Kind switch {
			EAcpToolKind.Read => "read",
			EAcpToolKind.Edit => "edit",
			EAcpToolKind.Delete => "delete",
			EAcpToolKind.Move => "move",
			EAcpToolKind.Search => "search",
			EAcpToolKind.Execute => "execute",
			EAcpToolKind.Think => "think",
			EAcpToolKind.Fetch => "fetch",
			_ => "other",
		};
	}
}
