namespace Pryts.Biz.Agent.Prompt;

using System.Runtime.InteropServices;
using System.Text;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Biz.Agent.Skills;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;
using Tsinswreng.CsTempus;

[Doc($$"""
{{nameof(IPromptBuilder)}} 的默認實現：系統提示五段＋由日誌投影的歷史。

系統提示的五段（順序固定，界面與測試都可依此斷言）:
1. 基礎指令（內嵌常量，寫清身份、工作目錄、工具使用原則、先讀後寫、不臆造）
2. 環境事實（當前時間、作業系統、工作目錄）
3. 說明檔（從工作目錄向上找 AGENTS.md，最多 8 層，總量上限 32KB，由遠及近原樣帶入）
4. 工具清單（工具的定義名稱與說明）
5. 技能清單（`.agents/skills/*/SKILL.md` 的 YAML 頭裡的名稱與描述）

*為何各段分開而不是拼成一段散文*: 每段的來源不同、失效條件也不同（時間會變、說明檔會被改、
工具會被註冊或移除）。分段之後，將來要快取或局部重建，只需重算受影響的那一段。

*為何說明檔由遠及近*: 越靠上層的說明越像「專案公約」，越靠工作目錄的越像「本次任務的補充」；
模型閱讀順序上，後面的更具體，故具體的放在後面。

*AOT*: 不碰反射；文件讀取用 System.IO 的異步 API。
""")]
public class SvcPromptBuilder : IPromptBuilder {
	[Doc("會話事件來源；歷史投影只從日誌派生，不另存一份。")]
	public ISessionStore Store { get; set; }

	[Doc("工具註冊表；工具清單段直接由它列，故新增工具不必改提示詞組裝。")]
	public IToolRegistry Tools { get; set; }

	[Doc("說明檔的層數上限；到根目錄為止，但最多這麼多層。")]
	public static i32 MaxAgentDocLevels => 8;

	[Doc("說明檔的總量上限（UTF-8 字節）；超出時截斷並明確標示。")]
	public static i32 MaxAgentDocBytes => 32 * 1024;

	[Doc("""
	兩段「重掃檔案」的短期快取存活時間。

	*效能取捨*: 同一輪內每一步都會重組系統提示，長會話下每步都重掃 AGENTS.md 與技能目錄
	是純浪費；但快取太久又會讓「剛改的 AGENTS.md／剛加的技能」遲遲看不到。
	5 秒是兩者的折衷：最多落後 5 秒，而一輪的通常時長遠大於 TTL。
	*不做精細失效*: 檔案 mtime、目錄樹雜湊都更準，但成本與出錯面更大；
	本階段只需要「不要每步都掃」。要立刻生效時呼叫 `ClearCache()`。
	""")]
	public TimeSpan CacheTtl { get; set; } = TimeSpan.FromSeconds(5);

	[Doc("說明檔段的快取；鍵是工作目錄。")]
	readonly Dictionary<str, (DateTimeOffset At, str Text)> DocCache = new(StringComparer.OrdinalIgnoreCase);

	[Doc("技能清單段的快取；鍵是工作目錄。")]
	readonly Dictionary<str, (DateTimeOffset At, str Text)> SkillCache = new(StringComparer.OrdinalIgnoreCase);

	[Doc("保護兩個快取字典；同一行程可能有多個會話同時組提示。")]
	readonly Lock CacheLock = new();

	[Doc("建構子；事件來源與工具註冊表不可為 null。")]
	public SvcPromptBuilder(ISessionStore Store, IToolRegistry Tools) {
		this.Store = Store;
		this.Tools = Tools;
	}

	public async Task<str> BuildSystem(str SessId, str Cwd, CT Ct) {
		// 0: 會話級系統提示覆寫只取代「基礎指令」那一段。
		//    環境事實、說明檔、工具清單、技能清單都是模型行動所需的事實；
		//    若連它們一起被覆寫，模型就看不到當前時間、工作目錄或有哪些工具可用。
		//    故覆寫是「換掉人設與規則」，不是「換掉整個系統提示」。
		var Meta = await Store.Get(SessId, Ct);
		var BaseSec = str.IsNullOrWhiteSpace(Meta?.SystemPrompt)
			? SecBase()
			: Meta!.SystemPrompt!;

		// 各段獨立求值：哪一段失敗或變慢不必牽連其他段；順序固定，方便測試與人工核對。
		var Secs = new List<str> {
			BaseSec,
			SecEnv(Cwd),
			await SecAgentDocsCached(Cwd, Ct),
			SecTools(),
			SecSkillsCached(Cwd),
		};
		// 空段(例如沒有 AGENTS.md)不留空白標題，避免提示詞裡出現沒有內容的節。
		return string.Join("\n\n", Secs.Where(x => !string.IsNullOrWhiteSpace(x)));
	}

	[Doc($$"""
	把會話日誌投影成給模型的消息歷史。

	*每步全量重建的固有成本(登記備查)*: 一次 {{nameof(BuildHistory)}} 要
	「讀完整份日誌→逐條投影→整段重組」, 成本 O(會話全長), 每個模型步都付一次。
	這是事件溯源形態的固有代價——歷史的唯一真相在日誌, 不另存投影快照,
	換來的是「壓縮、改寫、fork 之後歷史永遠一致」。
	長會話若真成爲瓶頸, 改進方向是快照+增量: 以「第 N 條事件之前的投影」
	落一份快照, 之後只投影增量; 快照失效條件(截斷/刪輪/壓縮)要一并設計。
	現階段(2026-12)會話長度尚在數千事件內, 不做。
	""")]
	public async Task<IList<LlmMsg>> BuildHistory(str SessId, CT Ct) {
		// 1: 事件是唯一真相，先把日誌讀全（壓縮與否、投影成什麼，全部由事件決定）。
		var Evs = new List<SessEv>();
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			Evs.Add(Ev);
		}
		// 2: 投影規則統一在 SessEvProjector，壓縮器也用同一份，兩處不會漂移。
		return await SessEvProjector.Project(Evs, Store, SessId, Ct);
	}

	[Doc("第一段：基礎指令。內容是常量，不隨會話變化。")]
	public static str SecBase() {
		return """
【基礎指令】
你是 Pryts，一個可調用工具的編碼助手。你的職責是把用戶的目標落到實際的文件與命令上，而不是只給建議。

工作目錄
- 一切相對路徑以「環境事實」中的工作目錄為基準。
- 不要在未確認的情況下假設工作目錄以外的路徑可讀或可寫。
- 需要跨目錄操作時，用絕對路徑或先確認目標存在。

工具使用原則
- 需要外部事實（文件內容、目錄結構、命令輸出、網頁內容）時調用工具取得，不要憑印象作答。
- 一次回覆可以包含多個互不依賴的工具調用；有依賴的調用要分步做，等結果再決定下一步。
- 工具失敗時讀清楚錯誤訊息，換一種做法或向用戶說明；不要原樣重試同一個失敗調用。
- 不要假裝調用了工具，也不要編造工具輸出。

先讀後寫
- 修改任何文件之前先讀取它；不了解現有內容就動手，等於用猜測覆蓋別人的工作。
- 局部修改優先於整檔重寫；整檔重寫會把未讀到的內容一併抹掉。
- 寫入前確認目標路徑；不要用通配或遞歸刪除處理不確定的路徑。

不臆造
- 不知道的事就查；查不到就說查不到，不要編造文件、API、命令輸出或測試結果。
- 陳述結論要能對應到讀過的內容或執行過的結果。
- 宣告完成之前先驗證：能編譯就編譯，能跑測試就跑測試，並如實報告結果。

回答風格
- 用用戶使用的語言回答；先給結論，再給必要的依據。
- 不要用表格或字符畫排版。
""";
	}

	[Doc("第二段：環境事實。時間每次組裝都重取，故長會話裡模型看到的時間不會停在開場。")]
	public static str SecEnv(str Cwd) {
		var Now = DateTimeOffset.Now;
		var Sb = new StringBuilder();
		Sb.AppendLine("【環境事實】");
		// 時間同時給人讀的格式與 Unix 毫秒：前者供模型理解，後者供它與日誌對照。
		// 行前綴與引擎的去重鍵共用 SysPromptVolatileLines（審查工-2）——改措辭兩端一起改,
		// 不會再出現「組裝端換了字、引擎認不出」的靜默失效。
		Sb.Append("當前時間：").AppendLine(Now.ToString("yyyy-MM-dd HH:mm:ss zzz"));
		Sb.Append("Unix 毫秒：").AppendLine(((i64)UnixMs.Now()).ToString());
		Sb.Append("作業系統：").AppendLine(RuntimeInformation.OSDescription);
		Sb.Append("架構：").AppendLine(RuntimeInformation.OSArchitecture.ToString());
		Sb.Append("工作目錄：").AppendLine(Cwd);
		return Sb.ToString().TrimEnd();
	}

	[Doc("第三段：說明檔。從工作目錄向上收集 AGENTS.md，由遠及近，總量有上限。")]
	public static async Task<str> SecAgentDocs(str Cwd, CT Ct) {
		// 1: 由工作目錄往上收集；層數與根目錄哪個先到就停在哪。
		var Found = new List<(str Path, str Text)>();
		DirectoryInfo? Dir;
		try {
			Dir = new DirectoryInfo(Path.GetFullPath(Cwd));
		}
		catch (Exception Ex) {
			// 路徑不合法時不讓整份系統提示失敗：提示詞少一段，比一輪完全開不起來好。
			AppLog.Warn($"說明檔掃描跳過：工作目錄 '{Cwd}' 無法解析（{Ex.Message}）。");
			return "";
		}
		for (var i = 0; Dir is not null && i < MaxAgentDocLevels; i++, Dir = Dir.Parent) {
			Ct.ThrowIfCancellationRequested();
			var PathDoc = Path.Combine(Dir.FullName, "AGENTS.md");
			if (!File.Exists(PathDoc)) {
				continue;
			}
			try {
				Found.Add((PathDoc, await File.ReadAllTextAsync(PathDoc, Ct)));
			}
			catch (Exception Ex) {
				AppLog.Warn($"說明檔 '{PathDoc}' 讀取失敗，已跳過：{Ex.Message}");
			}
		}
		if (Found.Count == 0) {
			return "";
		}

		// 2: 由遠及近排列，讓更具體(更靠近工作目錄)的說明排在後面。
		Found.Reverse();

		// 3: 依總量上限拼接；超出部分截斷並標明，不假裝完整。
		var Sb = new StringBuilder();
		Sb.AppendLine("【說明檔】");
		Sb.AppendLine("以下內容原樣來自工作目錄及其上層的 AGENTS.md，由遠及近排列。");
		var Used = 0;
		var Truncated = false;
		foreach (var (PathDoc, Text) in Found) {
			var Header = "### " + PathDoc + "\n";
			var HeaderBytes = Encoding.UTF8.GetByteCount(Header);
			if (Used + HeaderBytes >= MaxAgentDocBytes) {
				Truncated = true;
				break;
			}
			Sb.Append(Header);
			Used += HeaderBytes;

			var Remain = MaxAgentDocBytes - Used;
			var Body = Text;
			if (Encoding.UTF8.GetByteCount(Body) > Remain) {
				Body = TruncateToUtf8Bytes(Body, Remain);
				Truncated = true;
			}
			Sb.AppendLine(Body);
			Used += Encoding.UTF8.GetByteCount(Body);
			if (Truncated) {
				break;
			}
		}
		if (Truncated) {
			Sb.AppendLine("（說明檔總量超過上限，較後面的內容已截斷。）");
		}
		return Sb.ToString().TrimEnd();
	}

	[Doc("第四段：工具清單。名稱與說明都取自工具的靜態聲明，不在提示詞裡另寫一份。")]
	public str SecTools() {
		var Sb = new StringBuilder();
		Sb.AppendLine("【工具清單】");
		var All = Tools.All;
		if (All.Count == 0) {
			Sb.AppendLine("（本會話沒有可用的工具，只能憑已知資訊回答。）");
			return Sb.ToString().TrimEnd();
		}
		Sb.AppendLine("需要時直接調用；參數的 JSON Schema 由工具註冊表提供。");
		foreach (var Tool in All) {
			// 說明可能很長，但它是模型決定要不要用的主要依據，故原樣列出。
			Sb.Append("- ").Append(Tool.Def.Name).Append("：").AppendLine(Tool.Def.Description);
		}
		return Sb.ToString().TrimEnd();
	}

	[Doc("""
	說明檔段的快取版本：TTL 內直接回上次的字串。

	*為何只按 cwd 快取*: 說明檔的來源就是 cwd 及其上層，與會話無關；
	同一 cwd 的多個會話共用一份即可。
	""")]
	public async Task<str> SecAgentDocsCached(str Cwd, CT Ct) {
		lock (CacheLock) {
			if (DocCache.TryGetValue(Cwd, out var Hit) && DateTimeOffset.UtcNow - Hit.At < CacheTtl) {
				return Hit.Text;
			}
		}
		var Text = await SecAgentDocs(Cwd, Ct);
		lock (CacheLock) {
			DocCache[Cwd] = (DateTimeOffset.UtcNow, Text);
		}
		return Text;
	}

	[Doc("""
	技能清單段的快取版本：TTL 內直接回上次的字串。

	*為何值得快取*: 技能目錄可能有二十幾個子目錄，每個都要讀一次 SKILL.md；
	而同一輪的每一步系統提示都一樣，重掃只是浪費。
	*鍵為何含根清單*: 技能解析除了 cwd 還依賴 `PRYTS_SKILL_DIRS` 與顯式根;
	只拿 cwd 當鍵，改了環境變數或掛載點後會一直拿到舊清單。根清單本身很便宜(只是路徑解析)。
	""")]
	public str SecSkillsCached(str Cwd) {
		var Roots = SkillRoots.Resolve(Cwd);
		var Key = Cwd + "|" + string.Join(';', Roots);
		lock (CacheLock) {
			if (SkillCache.TryGetValue(Key, out var Hit) && DateTimeOffset.UtcNow - Hit.At < CacheTtl) {
				return Hit.Text;
			}
		}
		var Text = SecSkills(Roots);
		lock (CacheLock) {
			SkillCache[Key] = (DateTimeOffset.UtcNow, Text);
		}
		return Text;
	}

	[Doc("清空兩段快取；測試或設定變更後要立刻生效時用。")]
	public void ClearCache() {
		lock (CacheLock) {
			DocCache.Clear();
			SkillCache.Clear();
		}
	}

	[Doc("""
	第五段：技能清單。只列名稱與描述，正文等模型真要用時再載入。

	*根目錄怎麼找*: 交給 `SkillRoots`——顯式／環境變數／由 cwd 向上找 `.agents/skills`。
	與 `skill` 工具共用同一套規則，才不會出現「清單有、載入卻找不到」。
	""")]
	public static str SecSkills(str Cwd) {
		return SecSkills(SkillRoots.Resolve(Cwd));
	}

	[Doc("""
	技能清單段：給定解析後的根目錄。
	#Prm[Roots][技能根目錄; 空清單表示沒有技能。]
	""")]
	public static str SecSkills(IList<str> Roots) {
		var Sb = new StringBuilder();
		var Index = ReadSkillIndex(Roots);
		Sb.AppendLine("【技能清單】");
		if (Index.Count == 0) {
			Sb.AppendLine("（沒有找到技能。）");
			return Sb.ToString().TrimEnd();
		}
		Sb.AppendLine("這裡只給名稱與描述；要用某個技能時，讀取對應的 SKILL.md 取得正文。");
		foreach (var (Name, Desc, _) in Index) {
			Sb.Append("- ").Append(Name).Append("：").AppendLine(Desc);
		}
		return Sb.ToString().TrimEnd();
	}

	[Doc("""
	掃描指定工作目錄下的技能索引。
	#Rtn[依名稱排序的 (名稱, 描述, SKILL.md 路徑) 清單；沒有技能目錄時為空。]
	""")]
	public static IList<(str Name, str Desc, str Path)> ReadSkillIndex(str Cwd) {
		return ReadSkillIndex(SkillRoots.Resolve(Cwd));
	}

	[Doc("""
	掃描給定根目錄下的技能索引。
	#Prm[{{nameof(Roots)}}][技能根目錄；順序即掃描順序。]
	#Rtn[依名稱排序的 (名稱, 描述, SKILL.md 路徑) 清單；同名只留第一個。]
	""")]
	public static IList<(str Name, str Desc, str Path)> ReadSkillIndex(IList<str> Roots) {
		var R = new List<(str, str, str)>();
		foreach (var Entry in SkillCatalog.Scan(Roots)) {
			R.Add((Entry.Name, Entry.Description, Entry.FilePath));
		}
		return R;
	}

	[Doc($$"""
	解析 SKILL.md 開頭的 YAML 頭，只取 {{nameof(IPromptBuilder)}} 需要的 name 與 description。

	*為何自己寫這幾十行而不引入 YAML 庫*: 需要的只有兩個純量鍵；
	引入一個 YAML 解析器會多一條依賴與一份 AOT 風險，換來的只是用不到的功能。
	*支援的寫法*: `key: value` 與折疊/字面塊(`key: >`、`key: |`)，這已涵蓋倉庫裡既有的技能檔。
	#Rtn[名稱與描述；連 `---` 開頭都沒有或沒有 name 時回 null。]
	""")]
	public static (str Name, str Desc)? ParseSkillFront(str Text) {
		var Lines = Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		var i = 0;
		// 檔案開頭可能有空行，先跳過再找第一條分隔線。
		while (i < Lines.Length && str.IsNullOrWhiteSpace(Lines[i])) {
			i++;
		}
		if (i >= Lines.Length || Lines[i].Trim() != "---") {
			return null;
		}
		i++;

		str? Name = null;
		str? Desc = null;
		while (i < Lines.Length) {
			var Line = Lines[i];
			if (Line.Trim() == "---") {
				break;
			}
			var Colon = Line.IndexOf(':');
			if (Colon <= 0) {
				i++;
				continue;
			}
			var Key = Line[..Colon].Trim();
			var Val = Line[(Colon + 1)..].Trim();
			if (Key is not ("name" or "description")) {
				i++;
				continue;
			}

			if (Val is ">" or "|" or ">-" or "|-") {
				// 摺疊塊：後續縮排行都屬於這個值，直到出現非縮排行。
				var Block = new StringBuilder();
				i++;
				while (i < Lines.Length) {
					var Sub = Lines[i];
					var IsIndented = Sub.StartsWith(' ') || Sub.StartsWith('\t');
					if (!IsIndented && !str.IsNullOrWhiteSpace(Sub)) {
						break;
					}
					if (!str.IsNullOrWhiteSpace(Sub)) {
						if (Block.Length > 0) {
							Block.Append(Val.StartsWith('>') ? ' ' : '\n');
						}
						Block.Append(Sub.Trim());
					}
					i++;
				}
				var Folded = Block.ToString();
				if (Key == "name") {
					Name = Folded;
				}
				else {
					Desc = Folded;
				}
				continue;
			}

			var Single = Val.Trim('"', '\'');
			if (Key == "name") {
				Name = Single;
			}
			else {
				Desc = Single;
			}
			i++;
		}

		if (str.IsNullOrWhiteSpace(Name)) {
			return null;
		}
		return (Name!, Desc ?? "");
	}

	[Doc($$"""
	按 UTF-8 字節上限截斷字串；用二分搜尋，避免逐字元試算。

	*代理對（審查功-10）*: 二分切點可能落在代理對中間——那樣頭尾各留半個,
	兩邊都是無效字元（亂碼）。切在最後一個字元是高代理項時退一格, 照
	{{nameof(SessEvProjector.SafeHead)}} 的做法。
	""")]
	static str TruncateToUtf8Bytes(str Text, i32 MaxBytes) {
		if (MaxBytes <= 0) {
			return "";
		}
		var Lo = 0;
		var Hi = Text.Length;
		while (Lo < Hi) {
			var Mid = (Lo + Hi + 1) / 2;
			if (Encoding.UTF8.GetByteCount(Text.AsSpan(0, Mid)) <= MaxBytes) {
				Lo = Mid;
			}
			else {
				Hi = Mid - 1;
			}
		}
		// 切點正好停在高代理項上: 退一格讓代理對完整地留在（或完整地離開）結果裡。
		if (Lo > 0 && char.IsHighSurrogate(Text[Lo - 1])) {
			Lo--;
		}
		return Text[..Lo];
	}
}
