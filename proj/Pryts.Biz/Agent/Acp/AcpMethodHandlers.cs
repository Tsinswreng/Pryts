namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
ACP 方法的處理器集合, 以及「方法名 → 處理器」的路由表。

*為何用表而不是一大串 if/switch*: 每個方法都是一個獨立的小流程,
用表把「有哪些方法」與「怎麼處理」分開, 新增方法只要加一行與一個 partial 方法,
不必去改一個越長越難讀的 switch。
*不支援的方法不在這張表裡*: 未知方法由 {{nameof(AcpServer)}} 回 -32601,
已知但刻意不做的見 {{nameof(AcpUnsupportedMethods)}}。
""")]
public partial class AcpMethodHandlers {
	[Doc("會話與提示的引擎門面。")]
	public IAgentSvc Svc { get; set; }
	[Doc("會話持久化; `session/list` 與 `session/resume` 用。")]
	public ISessionStore Store { get; set; }
	[Doc("本連線的會話登記簿。")]
	public AcpSessRegistry Sessions { get; set; }
	[Doc("行為設定。")]
	public AcpServerCfg Cfg { get; set; }

	[Doc("方法名 → 處理器; 建構時填好, 之後只讀。")]
	readonly Dictionary<str, FnAcpMethod> _Table;

	[Doc("""
	建一組處理器。

	#Prm[Svc][引擎門面]
	#Prm[Store][會話持久化]
	#Prm[Sessions][會話登記簿]
	#Prm[Cfg][行為設定]
	""")]
	public partial AcpMethodHandlers(
		IAgentSvc Svc
		, ISessionStore Store
		, AcpSessRegistry Sessions
		, AcpServerCfg Cfg
	);

	[Doc("""
	查方法。

	#Prm[Method][方法名]
	#Rtn[處理器; 本端不處理該方法時 null]
	""")]
	public partial FnAcpMethod? Find(str Method);

	[Doc("""
	初始化方法與處理器的對應。

	*為何不直接在欄位初始化器裡建*: 表項要引用實例方法, 只能在建構期綁;
	集中一個方法也讓「到底有哪些方法」一眼看得到。
	""")]
	partial void BuildTable();

	[Doc("""
	`initialize`: 回協議版本與本端能力。

	*公布什麼就做什麼*: 公布 `image` 就真的收圖片; 不公布 MCP、終端、模式,
	也就真的不支援它們——能力宣告是客戶端判斷能不能用的唯一依據。
	""")]
	private partial Task<AcpMethodRtn> HandleInitialize(AcpCall Call, CT Ct);

	[Doc("""
	`authenticate`: 本端不需要身分驗證, 一律立即成功。

	*為何還要實作*: 有些客戶端不看 `authMethods` 就先呼叫它;
	回 -32601 會讓連線卡在登入步驟, 而本端其實根本不需要登入。
	""")]
	private partial Task<AcpMethodRtn> HandleAuthenticate(AcpCall Call, CT Ct);

	[Doc("""
	`session/new`: 建一個 Pryts 會話並登記到本連線。

	*參數*: 只接受 `cwd`(絕對路徑)。`mcpServers`、`additionalDirectories`、
	`systemPrompt` 一律明確拒絕——本輪不支援, 靜默忽略等於騙客戶端。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionNew(AcpCall Call, CT Ct);

	[Doc("""
	`session/list`: 列出已持久化的會話, 可按 `cwd` 過濾、用 `cursor` 分頁。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionList(AcpCall Call, CT Ct);

	[Doc("""
	`session/resume`: 恢復一個已持久化但本連線尚未持有的會話; 不回放舊更新。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionResume(AcpCall Call, CT Ct);

	[Doc("""
	`session/close`: 取消在跑的一輪並把會話從本連線移除; 持久化的日誌不動。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionClose(AcpCall Call, CT Ct);

	[Doc($$"""
	`session/delete`: 刪除一個已持久化的會話(日誌、元資料、附件)。

	*與 `session/close` 的差別*: close 只釋放本連線的所有權, 會話之後仍能 list／resume;
	delete 是不可逆的刪除, 之後 list 就看不到了。
	*若會話正由本連線使用*: 先取消在跑的輪並釋放所有權, 再刪檔, 避免刪完之後
	還有一輪在往同一個目錄寫事件。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionDelete(AcpCall Call, CT Ct);

	[Doc("""
	`session/set_config_option`: 本端只公布 `model`, 故只處理它。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionSetConfigOption(AcpCall Call, CT Ct);

	[Doc("""
	`session/prompt`: 跑一輪並在輪結束後回應。

	*為何要最後才回應*: 協議規定 prompt 的結果就是這一輪的結束;
	中途的進度一律走 `session/update` 通知。
	*取消*: 客戶端發 `session/cancel` 時, 本輪以 `cancelled` 正常結束, 不是錯誤。
	""")]
	private partial Task<AcpMethodRtn> HandleSessionPrompt(AcpCall Call, CT Ct);

	[Doc("""
	成形本端的 `configOptions` 陣列(目前只有 model)。

	#Prm[Sess][會話]
	#Rtn[configOptions 陣列的 JSON]
	""")]
	private partial str MkConfigOptionsJson(AcpSession Sess);

	[Doc("""
	列出可選模型: 宿主的清單在前, 當前模型若不在清單裡則補在最後。

	#Prm[Sess][會話]
	#Rtn[去重後的模型名清單]
	""")]
	private partial IList<str> MkModelChoices(AcpSession Sess);

	[Doc("""
	檢查「本輪明確不支援」的會話擴充參數。

	*為何要集中*: `session/new` 與 `session/resume` 都會收到這幾個欄位;
	兩處各寫一遍就有一處會漏, 客戶端於是得到「有時被拒、有時被忽略」的怪行為。

	#Prm[P][請求參數]
	#Rtn[有問題時失敗結果; 都沒問題時 null]
	""")]
	private partial AcpMethodRtn? ChkUnsupportedExtras(AcpParams P);

	[Doc("""
	路徑正規化的比較鍵。

	*為何要比規格化*: 客戶端給的 cwd 可能結尾多一個分隔符或大小寫不同;
	直接字串比較會把同一個目錄判成兩個。

	#Prm[Path][路徑]
	#Rtn[比較用的鍵]
	""")]
	private static partial str NormPath(str Path);

	[Doc("""
	成形 `{ "stopReason": … }`。

	#Prm[Reason][協議的停止原因]
	#Rtn[result 物件 JSON]
	""")]
	private static partial str MkStopReasonJson(str Reason);

	[Doc("""
	取本端版本字串。

	#Rtn[形如 `0.1.0`; 清單缺失時 `0.0.0`]
	""")]
	private static partial str MkVersion();

	[Doc("""
	把 `cwd` 參數讀成絕對路徑。

	#Prm[P][請求參數]
	#Prm[Cwd][讀到的絕對路徑; 失敗時為空字串]
	#Rtn[成功為真]
	""")]
	private static partial bool TryCwd(AcpParams P, out str Cwd);
}
