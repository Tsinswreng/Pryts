namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
一份已解析的技能。

*為何只留名稱與描述*：技能清單會進系統提示，模型據此決定要不要載入；
正文只在 `skill` 工具被呼叫時才讀，避免一開始就塞滿上下文。
""")]
public class SkillEntry {
	[Doc("技能名；取自 SKILL.md 的 YAML 頭，缺失時退回目錄名。")]
	public str Name {get;set;} = "";

	[Doc("一句話說明；取自 YAML 頭，缺失時取正文第一段。")]
	public str Description {get;set;} = "";

	[Doc("技能目錄的絕對路徑。")]
	public str Dir {get;set;} = "";

	[Doc("SKILL.md 的絕對路徑。")]
	public str FilePath {get;set;} = "";
}

[Doc("""
技能目錄的掃描與解析。

*目錄約定*：每個技能是一個子目錄，裡面有 `SKILL.md`；YAML 頭用 `---` 包住，
`name` 與 `description` 兩個鍵是清單要用的。也接受「給定的目錄本身就是技能目錄」。

*為何自己解析 YAML*：只需要兩個標量鍵，引入 YAML 套件會多一個依賴；
技能頭由本專案作者維護，格式穩定，兩鍵解析足夠且 AOT 安全。

*只收 SKILL.md*：目錄裡只有 `SKILL.typ` 時記一條警告(每個目錄一次)；
靜默跳過會讓「技能存在卻列不出來」變成無從追查的怪事。
""")]
public static partial class SkillCatalog {
	[Doc($$"""
	掃描多個根目錄下的技能。
	#Prm[{{nameof(Dirs)}}][根目錄清單；不存在的目錄靜默略過。]
	#Rtn[按名稱排序的技能清單；同名技能只留第一次出現的。]
	""")]
	public static partial IList<SkillEntry> Scan(IList<str> Dirs);

	[Doc($$"""
	按名稱找技能；名稱比較不分大小寫，也接受目錄名。
	#Prm[{{nameof(Dirs)}}][根目錄清單。]
	#Prm[{{nameof(Name)}}][技能名或目錄名。]
	#Rtn[找到的技能；沒有時 null。]
	""")]
	public static partial SkillEntry? Find(IList<str> Dirs, str Name);

	[Doc("技能正文的讀取上限(位元組); 超過只讀開頭並標明截斷。")]
	public const i32 MaxBodyBytes = 512 * 1024;

	[Doc("掃描索引時只讀開頭這麼多位元組; YAML 頭不會超過它。")]
	public const i32 FrontMatterBytes = 8 * 1024;

	[Doc($$"""
	讀取技能正文（去掉 YAML 頭）。
	#Prm[{{nameof(Entry)}}][技能。]
	#Rtn[正文；超過 {{nameof(MaxBodyBytes)}} 時只回開頭並附截斷說明；讀不到時拋 `IOException`，由工具層轉成錯誤結果。]
	""")]
	public static partial str LoadBody(SkillEntry Entry);

	[Doc($$"""
	列出技能目錄下除了 SKILL.md 以外的檔案與子目錄（只列名字）。
	#Prm[{{nameof(Entry)}}][技能。]
	#Rtn[排序後的相對名稱；子目錄以 `/` 結尾。]
	""")]
	public static partial IList<str> ListOtherFiles(SkillEntry Entry);
}
