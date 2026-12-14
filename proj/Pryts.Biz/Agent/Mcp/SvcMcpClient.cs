namespace Pryts.Biz.Agent.Mcp;

using System.Collections.Concurrent;
using System.Text.Json;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
一個 MCP 伺服器的客戶端: 做握手、列工具、呼工具。

*為何要 id 配對*: 同一條連線上可能同時有多個請求在飛; 回應只帶 id,
故用 {{nameof(_Pending)}} 把 id 對回等待者。讀取迴圈只有一條,
寫入由呼叫方各自排隊, 兩者互不阻塞。

*通知與伺服器請求*: 伺服器主動發的通知(沒有 id)一律記錄到
{{nameof(Notifications)}}, 不影響協議; 伺服器反過來發請求時,
本客戶端只提供工具, 其餘一律回 MethodNotFound——誠實拒絕比假裝支援好。

*錯誤語義*: 啟動失敗、請求逾時、JSON-RPC 錯誤都拋 {{nameof(McpErr)}};
工具執行的失敗(含 `isError`)則是 {{nameof(ToolOut)}} 的失敗, 不拋。
""")]
public partial class SvcMcpClient : IAsyncDisposable{
	[Doc("伺服器配置; 名字用於錯誤訊息與工具名前綴。")]
	public McpServerCfg Cfg {get;set;}

	[Doc("逾時與客戶端身分。")]
	public OptMcp Opt {get;set;}

	[Doc("stdio 傳輸; 測試可換成別的實例。")]
	public McpStdioTransport Transport {get;set;}

	[Doc("收到的伺服器通知(原始 JSON 行), 供排查; 只保留最近若干條。")]
	public IList<str> Notifications {get;} = [];

	[Doc("是否已啟動、子進程還在, 且讀取迴圈沒有失敗。")]
	public bool IsRunning => Transport.Pid is not null && Failure is null;

	[Doc("子進程 id; 未啟動或已釋放時為 null。測試靠它確認進程真的被回收。")]
	public i32? Pid => Transport.Pid;

	[Doc("子進程 stderr 的尾巴; 啟動失敗時附在錯誤訊息裡。")]
	public str StderrTail => Transport.StderrTail;

	[Doc("待回應的請求; 鍵是 JSON-RPC id, 值是等待中的結果。")]
	private readonly ConcurrentDictionary<i64, TaskCompletionSource<JsonDocument>> _Pending = new();

	[Doc("下一個請求 id; 單調遞增即可, 不要求從 1 開始。")]
	private i64 _NextId;

	[Doc("讀取迴圈; 啟動後一直跑到子進程關閉輸出。")]
	private Task? _ReadLoop;

	[Doc("""
	讀取迴圈失敗的原因; null 表示沒有失敗。

	*為何要有這個狀態*: 迴圈是 detached 任務, 例外若只往上拋就變成未觀察任務,
	呼叫方只會看到請求逾時, 查不到真正原因; 記在這裡之後, `IsRunning` 與錯誤訊息都能反映它。
	""")]
	public McpErr? Failure {get;set;}

	[Doc($$"""
	建立客戶端(尚未啟動), 使用預設選項。
	#Prm[{{nameof(Cfg)}}][伺服器配置。]
	""")]
	public partial SvcMcpClient(McpServerCfg Cfg);

	[Doc($$"""
	建立客戶端(尚未啟動)。
	#Prm[{{nameof(Cfg)}}][伺服器配置。]
	#Prm[{{nameof(Opt)}}][策略選項; null 表示用預設值。]
	#Prm[{{nameof(Transport)}}][傳輸; null 表示用內建的 stdio 傳輸。]
	""")]
	public partial SvcMcpClient(McpServerCfg Cfg, OptMcp? Opt, McpStdioTransport? Transport);

	[Doc($$"""
	起子進程並完成 initialize 握手; 失敗時會回收子進程再拋。
	#Prm[{{nameof(Ct)}}][取消。]
	#Throw[{{nameof(McpErr)}}][啟動或握手失敗時。]
	""")]
	public partial Task StartAsync(CT Ct);

	[Doc($$"""
	列出伺服器提供的全部工具(自動跟完分頁)。
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[工具清單; 伺服器沒提供工具時為空列表。]
	#Throw[{{nameof(McpErr)}}][協議錯誤或逾時。]
	""")]
	public partial Task<IList<McpToolInfo>> ListToolsAsync(CT Ct);

	[Doc($$"""
	呼叫一次工具。
	#Prm[{{nameof(ToolName)}}][伺服器側的工具名(不含前綴)。]
	#Prm[{{nameof(ArgsJson)}}][模型給的參數 JSON; 空串視同 `{}`。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[工具結果; 內容由 `content` 陣列的文字項拼接而成。]
	""")]
	public partial Task<ToolOut> CallToolAsync(str ToolName, str ArgsJson, CT Ct);

	[Doc("關閉子進程並讓所有等待中的請求失敗。重複呼叫無害。")]
	public partial ValueTask DisposeAsync();

	[Doc("一直讀伺服器的輸出行, 按 id 分派回應。")]
	private partial Task ReadLoopAsync();

	[Doc("處理一行輸入: 回應、通知、或伺服器反過來發的請求。")]
	private partial void OnLine(str Line);

	[Doc("發一個請求並等它的回應; 回應的 JSON 文件所有權交給呼叫方。")]
	private partial Task<JsonDocument> RequestAsync(str Method, str? ParamsJson, CT Ct);

	[Doc("回一個 MethodNotFound 錯誤; 失敗只記錄, 不再拋。")]
	private partial Task RespondUnsupportedAsync(i64 Id, str Method);

	[Doc("讓所有等待中的請求以同一個原因失敗。")]
	private partial void FailAllPending(str Message);

	[Doc("取 `result`; 有 `error` 或兩者皆無時拋協議錯誤。")]
	private static partial JsonElement GetResult(JsonDocument Doc);

	[Doc("取字串成員; 不是物件、沒有這個成員或型別不符時回 null。")]
	private static partial str? ReadStr(JsonElement Obj, str Name);

	[Doc("記錄一條通知; 只保留最近若干條, 避免長跑時無限成長。")]
	private partial void RecordNotification(str Line);

	[Doc("把 stderr 尾巴接成錯誤訊息的一部分; 沒有內容時回空串。")]
	private static partial str MkStderrSuffix(str Tail);
}
