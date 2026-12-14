namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;
using Tsinswreng.CsKeyNode;

[Doc($$"""
客戶端配置鍵族（CsKeyNode）。

*鍵與值分離*：鍵在這裡聲明（有靜態型別、有默認值、可跳轉），值從
AppCfg 的兩個源裡按路徑取。業務側一律用 `AppCfg.Inst.Get(KeysAppCfg.Xxx)`，
不得出現字符串鍵名。

*路徑是分段而非字符串*：`TryGet` 收的是 `IReadOnlyList<str>`，所以鍵裡的
{{nameof(MkrKeyNode)}} 分隔符只用於顯示與日誌，不參與取值。

*默認值的去處*：靜態型別鍵上的第三個參數就是默認值。配置裡沒有這個鍵時，
`ICfgReaderExtn.Get<T>` 直接回它——業務側不必再寫一次 `?? 16.0` 這種重複。
""")]
public class KeysAppCfg : KeysDeclBase<KeysAppCfg>, IStaticKeysDecl {

	[Doc("本族共用的節點製造器；分隔符只影響顯示，不參與取值。")]
	public static MkrKeyNode _MkrKeyNode { get; } = new() { PathSep = "/" };

	[Doc("服務端基地址，例如 `http://192.168.1.10:5080`。空串表示用內建的默認值。")]
	public static KeyNode<str> ServerBaseUrl = Mk(null, [nameof(ServerBaseUrl)], "");

	[Doc("界面語言代碼，例如 `zh-Hant`、`en`。空串等於沒設，會退回鍵上的默認值。")]
	public static KeyNode<str> Lang = Mk(null, [nameof(Lang)], "zh-Hant");

	[Doc("""
	引導鍵：GUI 保存的那份配置檔的路徑。相對路徑以應用儲存區為基準，絕對路徑照用。
	檔案內容是 JSONC，允許 `//` 註釋。
	它可以被開發者那份出廠配置改寫，所以實際位置要在讀過出廠配置之後才決定。

	這裡的默認值是默認檔名的*唯一*出處：不再另設一個同名常量，
	否則出廠檔把這個鍵設成空串時，就會有兩處都想決定「改用什麼檔名」。
	""")]
	public static KeyNode<str> RwCfgPath = Mk(null, [nameof(RwCfgPath)], "App.Rw.jsonc");

	[Doc("模型供應商的接口基地址。OpenAI 兼容協議, 結尾不含斜線。")]
	public static KeyNode<str> ApiBaseUrl = Mk(null, [nameof(ApiBaseUrl)], "https://api.deepseek.com");

	[Doc("模型供應商的 API 金鑰。不得寫進版本控制; 出廠配置只留空串。")]
	public static KeyNode<str> ApiKey = Mk(null, [nameof(ApiKey)], "");

	[Doc("""
	預設模型名。

	空串表示「未配置」——呼叫方應提示使用者去設定，而不是假裝有一個可用的默認模型;
	模型清單見 {{nameof(Models)}}。
	""")]
	public static KeyNode<str> Model = Mk(null, [nameof(Model)], "");

	[Doc("""
	可選模型清單, 內容是 JSON 陣列。

	每項 `{ "id": "deepseek-v4.1-flash-1017", "name": "顯示名稱" }`;
	空字串或 `[]` 表示未配置。解析不合法時只記警告, 由界面提示使用者重新設定。
	""")]
	public static KeyNode<str> Models = Mk(null, [nameof(Models)], "[]");

	[Doc("""
	是否允許 `web_fetch` 抓私網、迴環與保留位址; 默認 false(擋)。

	打開等於信任模型與提示詞, 只在完全隔離的內網或本機除錯時使用。
	""")]
	public static KeyNode<bool> WebAllowPrivate = Mk(null, [nameof(WebAllowPrivate)], false);

	[Doc("一輪之內最多走幾步, 防止無限循環。")]
	public static KeyNode<i32> MaxSteps = Mk(null, [nameof(MaxSteps)], 100);

	[Doc("權限模式: `full` 或 `readonly`。")]
	public static KeyNode<str> PermMode = Mk(null, [nameof(PermMode)], "full");

	[Doc("上下文壓縮的觸發閾值, 以估算 token 計。")]
	public static KeyNode<i32> CompactThreshold = Mk(null, [nameof(CompactThreshold)], 60000);

	[Doc("工作目錄; 空串表示用進程的當前目錄。")]
	public static KeyNode<str> Cwd = Mk(null, [nameof(Cwd)], "");

	[Doc("""
	MCP 伺服器清單, 內容是 JSON 陣列。

	每項 `{ "name": "...", "command": "...", "args": ["..."], "cwd": "...", "env": {"K":"V"} }`;
	空字串或 `[]` 表示不掛任何 MCP 伺服器。內容不合法時只記警告, 不讓應用起不來。
	""")]
	public static KeyNode<str> McpServers = Mk(null, [nameof(McpServers)], "[]");

	[Doc("同一會話最多同時存在幾個子智能體; 0 表示不限。")]
	public static KeyNode<i32> SubagentMaxPerSess = Mk(null, [nameof(SubagentMaxPerSess)], 4);

	[Doc("壓縮摘要的提示詞; 空串表示用引擎內建的。")]
	public static KeyNode<str> CompactPrompt = Mk(null, [nameof(CompactPrompt)], "");

	[Doc("命令閘門規則的 JSON 陣列; 空陣列表示不攔任何命令。每項 {pattern, level, note}。")]
	public static KeyNode<str> CmdGateRules = Mk(null, [nameof(CmdGateRules)], "");

	[Doc("命令閘門是否啟用; 關掉之後 bash 不再攔危險命令。")]
	public static KeyNode<i32> CmdGateEnabled = Mk(null, [nameof(CmdGateEnabled)], 1);
}
