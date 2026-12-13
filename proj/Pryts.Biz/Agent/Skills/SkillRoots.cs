namespace Pryts.Biz.Agent.Skills;

using Tsinswreng.CsCore;

[Doc("""
技能根目錄的解析。

*為何要獨立成一個東西*: `SvcPromptBuilder` 與 `skill` 工具都要找技能; 兩邊各寫一遍
「由 cwd 往上找」遲早不一致——一邊找得到、另一邊找不到, 模型就會看到清單卻載入失敗。

*搜尋順序*: 顯式 `paths` → 環境變數 `PRYTS_SKILL_DIRS` → 由 cwd 逐層向上找 `.agents/skills`。
顯式與環境變數的相對路徑都以 cwd 為基準; 向上找最多 8 層, 找到第一個就停(不再往上)。

*為何向上找*: 技能通常放在工作區根(`<workspace>/.agents/skills`), 而會話 cwd 是某個子專案;
只認 cwd 會讓整個工作區的技能全部不可見。
""")]
public static partial class SkillRoots{
	[Doc("覆寫技能根目錄的環境變數名; 多個以作業系統的路徑分隔符隔開。")]
	public const str EnvVar = "PRYTS_SKILL_DIRS";

	[Doc("由 cwd 起算最多往上找幾層。")]
	public static i32 MaxLevelsUp => 8;

	[Doc("技能目錄相對於容器目錄的兩段路徑。")]
	public const str AgentsDirName = ".agents";

	[Doc("技能目錄名。")]
	public const str SkillsDirName = "skills";

	[Doc($$"""
	解析本次要用的技能根目錄。
	#Prm[{{nameof(Cwd)}}][會話工作目錄; 相對路徑以它為基準。]
	#Prm[{{nameof(Explicit)}}][顯式指定的根目錄; 非空時優先且不再看環境變數與上層。]
	#Rtn[根目錄清單(絕對路徑); 什麼都沒找到時為空。]
	""")]
	public static partial IList<str> Resolve(str Cwd, IList<str>? Explicit = null);

	[Doc($$"""
	由 cwd 逐層向上找 `.agents/skills`。
	#Prm[{{nameof(Cwd)}}][起點目錄。]
	#Rtn[第一個找到的技能根目錄(絕對路徑); 找不到時為 null。]
	""")]
	public static partial str? FindUpwards(str Cwd);

	[Doc($$"""
	把一個路徑正規化成絕對路徑; 相對路徑以 cwd 為基準。
	#Prm[{{nameof(Path)}}][原始路徑; 可帶引號與首尾空白。]
	#Prm[{{nameof(Cwd)}}][基準目錄。]
	#Rtn[絕對路徑; 空字串或非法路徑時為 null。]
	""")]
	public static partial str? Normalize(str Path, str Cwd);
}
