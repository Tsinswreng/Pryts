namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
ACP agent 端的行為設定。

*為什麼這些是設定而不是寫死的常量*: 上下文窗口大小、模型清單、單行上限都隨部署而變,
寫死等於把「換一個模型」變成「改一次程式」。
*為什麼宿主目前只拿到一份預設值*: 本輪的宿主入口簽名固定為
`AcpStdioHost.Run(Stream, Stream, IAgentSvc, ISessionStore, CT)`, 由宿主決定要不要在未來
傳入自訂設定; 預設值本身是明確可覆寫的, 不是暗中的約束。
""")]
public class AcpServerCfg {
	[Doc("單行位元組上限的預設值; 16 MiB 足夠容納一張圖片的 Base64, 又不至於任性吃記憶體。")]
	public const i32 DefaultMaxLineBytes = 16 * 1024 * 1024;

	[Doc("session/list 一頁的預設條數。")]
	public const i32 DefaultListPageSize = 100;

	[Doc("""
	斷線收尾時等在飛請求的上限(毫秒)。

	*為何要有上限*: 客戶端關了 stdin 之後, 引擎若不理會取消, 等下去就等於行程不退出;
	五秒足夠讓正常的輪收尾, 又不會把「關不掉」變成新問題。
	""")]
	public const i32 DefaultDrainTimeoutMs = 5_000;

	[Doc("""
	上下文窗口的預設 token 數。

	*為何要有預設值*: `usage_update` 要求同時給「已用」與「窗口大小」,
	而 {{nameof(Pryts.Core.Session.SessEv)}} 的用量事件只有 token 數、沒有窗口大小。
	宿主知道確實窗口時應該覆寫; 這個值只是讓用量至少能被顯示出來。
	""")]
	public const i64 DefaultContextWindowTokens = 200_000;

	[Doc("單行位元組上限; 超過的行丟棄並回一個解析錯誤, 連線不斷。")]
	public i32 MaxLineBytes { get; set; } = DefaultMaxLineBytes;

	[Doc("session/list 一頁最多回幾個會話。")]
	public i32 ListPageSize { get; set; } = DefaultListPageSize;

	[Doc("上下文窗口的 token 數; 用於 usage_update 的 size。不大於 0 時不發用量更新。")]
	public i64 ContextWindowTokens { get; set; } = DefaultContextWindowTokens;

	[Doc($$"""
	會話沒指定模型時採用的默認模型; null 表示不公布當前值。

	*為何要有它*: 引擎的模型默認值來自全局配置, 而 ACP 會話在 `session/new` 時通常不帶模型。
	若這裡留空, 客戶端看到的 model 配置選項就是「當前值空、可選值空」的空下拉;
	宿主把配置裡的模型名帶進來, 下拉才有東西可顯示, 也才對得上實際使用的模型。
	""")]
	public str? DefaultModel { get; set; }

	[Doc("""
	公布給客戶端的模型清單。

	*為何由宿主給*: 可選模型來自模型服務目錄, ACP 這一層不該自己去猜;
	清單為空時仍會公布 model 這個配置選項, 只是沒有可切換的預設值。
	""")]
	public IList<str> ModelOptions { get; set; } = [];

	[Doc("agentInfo 裡的名字。")]
	public str AgentName { get; set; } = "Pryts";
}
