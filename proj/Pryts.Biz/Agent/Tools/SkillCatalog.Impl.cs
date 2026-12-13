namespace Pryts.Biz.Agent.Tools;

using System.Collections.Concurrent;
using System.Text;
using Pryts.Core;

// 實現文件：只放 SkillCatalog 的函數實現，聲明見 SkillCatalog.cs。
public static partial class SkillCatalog {
	[Doc("已經警告過「只有 SKILL.typ」的目錄; 避免每次掃描都刷同一條日誌。")]
	static readonly ConcurrentDictionary<str, byte> _TypOnlyWarned = new(StringComparer.OrdinalIgnoreCase);

	public static partial IList<SkillEntry> Scan(IList<str> Dirs) {
		var R = new List<SkillEntry>();
		var Seen = new HashSet<str>(StringComparer.OrdinalIgnoreCase);

		foreach (var RawDir in Dirs) {
			if (str.IsNullOrWhiteSpace(RawDir)) {
				continue;
			}

			// 1: 給定的目錄本身也可能就是一個技能。
			TryAdd(RawDir, R, Seen);

			// 2: 子目錄才是常規形態。取不到子目錄（權限、競態）就跳過這個根。
			str[] Subs;
			try {
				Subs = Directory.GetDirectories(RawDir);
			} catch (Exception ex) when (
				ex is IOException
				or UnauthorizedAccessException
				or System.Security.SecurityException
			) {
				continue;
			}
			foreach (var Sub in Subs) {
				TryAdd(Sub, R, Seen);
			}
		}

		R.Sort((X, Y) => string.CompareOrdinal(X.Name, Y.Name));
		return R;
	}

	public static partial SkillEntry? Find(IList<str> Dirs, str Name) {
		if (str.IsNullOrWhiteSpace(Name)) {
			return null;
		}
		foreach (var Entry in Scan(Dirs)) {
			if (string.Equals(Entry.Name, Name, StringComparison.OrdinalIgnoreCase)) {
				return Entry;
			}
			if (string.Equals(
				System.IO.Path.GetFileName(Entry.Dir)
				,Name
				,StringComparison.OrdinalIgnoreCase
			)) {
				return Entry;
			}
		}
		return null;
	}

	public static partial str LoadBody(SkillEntry Entry) {
		var Text = File.ReadAllText(Entry.FilePath, Encoding.UTF8);
		return ParseText(Text, out _, out _);
	}

	public static partial IList<str> ListOtherFiles(SkillEntry Entry) {
		var R = new List<str>();
		try {
			foreach (var File in Directory.GetFiles(Entry.Dir)) {
				if (string.Equals(File, Entry.FilePath, StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				R.Add(System.IO.Path.GetFileName(File));
			}
			foreach (var Sub in Directory.GetDirectories(Entry.Dir)) {
				R.Add(System.IO.Path.GetFileName(Sub) + "/");
			}
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			// 列不出來就回目前為止的結果；工具仍可載入正文。
		}
		R.Sort(StringComparer.Ordinal);
		return R;
	}

	[Doc("若目錄裡有 SKILL.md 就解析並加入；同名只留第一個。")]
	static void TryAdd(str Dir, IList<SkillEntry> R, HashSet<str> Seen) {
		var FilePath = System.IO.Path.Combine(Dir, "SKILL.md");
		if (!File.Exists(FilePath)) {
			// 只有 .typ 的技能目錄: 不是本載入器能吃的形態, 但也不該讓人以為它「不存在」。
			var TypPath = System.IO.Path.Combine(Dir, "SKILL.typ");
			if (File.Exists(TypPath) && _TypOnlyWarned.TryAdd(Dir, 0)) {
				AppLog.Warn($"技能目錄 '{Dir}' 只有 SKILL.typ 而沒有 SKILL.md, 已跳過; 請補一份 SKILL.md。");
			}
			return;
		}

		str Name;
		str Description;
		try {
			ParseText(File.ReadAllText(FilePath, Encoding.UTF8), out Name, out Description);
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return;
		}

		if (str.IsNullOrWhiteSpace(Name)) {
			Name = System.IO.Path.GetFileName(Dir);
		}
		if (!Seen.Add(Name)) {
			return;
		}
		R.Add(new SkillEntry {
			Name = Name,
			Description = Description,
			Dir = System.IO.Path.GetFullPath(Dir),
			FilePath = System.IO.Path.GetFullPath(FilePath),
		});
	}

	[Doc("解析 SKILL.md：回傳正文，並取出 YAML 頭的 name／description。")]
	static str ParseText(str Text, out str Name, out str Description) {
		Name = "";
		Description = "";

		// 1: 統一換行，方便按行處理；正文最後再原樣（除了頭部）返回。
		var Lines = Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

		// 2: 找 YAML 頭的開始與結束。開頭允許空行。
		var First = 0;
		while (First < Lines.Length && string.IsNullOrWhiteSpace(Lines[First])) {
			First++;
		}
		if (First >= Lines.Length || Lines[First].Trim() != "---") {
			return Text.TrimStart('\r', '\n');
		}

		var End = -1;
		for (var i = First + 1; i < Lines.Length; i++) {
			if (Lines[i].Trim() == "---") {
				End = i;
				break;
			}
		}
		if (End < 0) {
			// 沒有結束標記：整份當正文，不猜。
			return Text.TrimStart('\r', '\n');
		}

		// 3: 解析兩個鍵。支援 `key: value` 與 `key: >`／`|` 的縮進續行。
		var Dict = new Dictionary<str, str>(StringComparer.OrdinalIgnoreCase);
		for (var i = First + 1; i < End; i++) {
			var Line = Lines[i];
			if (string.IsNullOrWhiteSpace(Line)) {
				continue;
			}
			if (Line[0] == ' ' || Line[0] == '\t') {
				continue;
			}
			var Colon = Line.IndexOf(':');
			if (Colon < 0) {
				continue;
			}
			var Key = Line[..Colon].Trim();
			var Val = Line[(Colon + 1)..].Trim();
			if (Val is ">" or "|" or ">-" or "|-") {
				var Parts = new List<str>();
				while (i + 1 < End
					&& (Lines[i + 1].StartsWith(' ') || Lines[i + 1].StartsWith('\t'))) {
					i++;
					Parts.Add(Lines[i].Trim());
				}
				Dict[Key] = string.Join(Val.StartsWith('|') ? "\n" : " ", Parts);
				continue;
			}
			Dict[Key] = Unquote(Val);
		}

		if (Dict.TryGetValue("name", out var GotName)) {
			Name = GotName;
		}
		if (Dict.TryGetValue("description", out var GotDesc)) {
			Description = GotDesc;
		}

		// 4: 正文＝結束標記之後的全部內容，去掉開頭空行。
		var Body = string.Join("\n", Lines[(End + 1)..]).TrimStart('\n');
		if (str.IsNullOrWhiteSpace(Description)) {
			Description = FirstParagraph(Body);
		}
		return Body;
	}

	[Doc("去掉 YAML 單／雙引號。")]
	static str Unquote(str Val) {
		if (Val.Length >= 2
			&& ((Val[0] == '"' && Val[^1] == '"') || (Val[0] == '\'' && Val[^1] == '\''))) {
			return Val[1..^1];
		}
		return Val;
	}

	[Doc("取正文第一段非空、非標題的文字，作為缺失 description 的兜底。")]
	static str FirstParagraph(str Body) {
		foreach (var Line in Body.Split('\n')) {
			var Trimmed = Line.Trim();
			if (Trimmed.Length == 0 || Trimmed.StartsWith('#')) {
				continue;
			}
			return Trimmed;
		}
		return "";
	}
}
