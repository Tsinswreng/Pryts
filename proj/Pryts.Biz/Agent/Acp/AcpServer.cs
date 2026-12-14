namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
ACP 連線的主迴圈: 讀一行、分派、寫回應。

*為何不為每個請求開執行緒等它*: `session/prompt` 可能要跑幾分鐘,
若在讀取迴圈裡等它, 客戶端就無法在此期間發 `session/cancel`。
故請求一律丢到背景任務, 讀取迴圈繼續讀; 回應由各自的任務寫回。
*EOF 即退出*: 客戶端關閉 stdin 等於斷線; 本端取消所有在跑的輪,
等在飛的請求把回應寫完(有上限)就返回, 不會留下半條連線。
*取消*: 讀與寫都吃 {{nameof(CT)}}, 行程要停時不會卡在 I/O 上。
""")]
public partial class AcpServer {
	[Doc("引擎門面。")]
	public IAgentSvc Svc { get; set; }
	[Doc("會話持久化。")]
	public ISessionStore Store { get; set; }
	[Doc("行為設定。")]
	public AcpServerCfg Cfg { get; set; }
	[Doc("本連線的會話登記簿。")]
	public AcpSessRegistry Sessions { get; set; }

	[Doc("方法處理器; 建構時與路由表一併建立。")]
	readonly AcpMethodHandlers _Handlers;

	[Doc("在飛的請求任務; 停機時要等它們把回應寫完。")]
	readonly List<Task> _Inflight = [];

	[Doc("保護 `_Inflight` 的鎖; 任務完成時會在別的執行緒上移除自己。")]
	readonly Lock _InflightLock = new();

	[Doc("""
	建一個連線。

	#Prm[Svc][引擎門面]
	#Prm[Store][會話持久化]
	#Prm[Cfg][行為設定; 省略時用預設值]
	""")]
	public partial AcpServer(IAgentSvc Svc, ISessionStore Store, AcpServerCfg? Cfg = null);

	[Doc("""
	跑完整條連線, 直到 EOF 或取消。

	#Prm[In][輸入流, 通常是 stdin]
	#Prm[Out][輸出流, 通常是 stdout]
	#Prm[Ct][取消令牌; 一取消就停止讀取並收尾]
	""")]
	public partial Task Run(Stream In, Stream Out, CT Ct);

	[Doc("""
	讀取迴圈。

	#Prm[Reader][行讀取器]
	#Prm[Out][協議出口]
	#Prm[Ct][取消令牌]
	""")]
	private partial Task Loop(AcpLineReader Reader, IAcpOut Out, CT Ct);

	[Doc("""
	把一個請求丢到背景處理。

	#Prm[Msg][請求]
	#Prm[Out][協議出口]
	#Prm[Ct][取消令牌]
	""")]
	partial void Dispatch(AcpInMsg Msg, IAcpOut Out, CT Ct);

	[Doc("""
	處理單個請求並寫回回應; 任何例外都轉成協議錯誤, 不讓迴圈死掉。

	#Prm[Msg][請求]
	#Prm[Out][協議出口]
	#Prm[Ct][取消令牌]
	""")]
	private partial Task HandleRequest(AcpInMsg Msg, IAcpOut Out, CT Ct);

	[Doc("""
	處理通知; 通知永遠不回回應。

	#Prm[Msg][通知]
	""")]
	partial void HandleNotification(AcpInMsg Msg);

	[Doc("""
	送一條錯誤回應。

	*為何要單獨一個方法*: 解析失敗、行太長這些情況手上根本沒有請求物件,
	只有一個「該回什麼錯誤」; 集中一個入口才不會四處拼錯誤外殼。

	#Prm[Out][協議出口]
	#Prm[Id][請求 id; 沒有就傳 default, 會寫成 null]
	#Prm[Code][錯誤碼]
	#Prm[Msg][原因]
	#Prm[Ct][取消令牌]
	""")]
	private static partial Task SendErr(IAcpOut Out, JsonElement Id, i32 Code, str Msg, CT Ct);

	[Doc("""
	成形錯誤回應的 data: 帶上是哪個方法不支援。

	#Prm[Method][方法名]
	#Rtn[data 物件 JSON]
	""")]
	private static partial str MkErrData(str Method);

	[Doc($$"""
	停機收尾: 取消所有在跑的輪與在飛的請求, 等在飛的請求收尾。

	*為何要取消在飛請求的令牌*: 只取消各會話的輪, 其他卡在等待上的請求(例如鎖、
	持久化 IO)不會結束; 收尾就只剩逾時一條路。取消之後它們會以取消例外退出,
	不再往已關閉的流寫。
	*逾時之後*: 呼叫 {{nameof(IAcpOut.Close)}} 把輸出標記為已關閉,
	仍在飛的任務即使醒來寫回應, 也只會被丟棄。

	#Prm[Out][協議出口]
	#Prm[InflightCts][在飛請求的取消源; 收尾時取消]
	#Prm[Ct][連線令牌; 只用来判斷是否已經被取消, 不用來中斷等待]
	""")]
	private partial Task Drain(IAcpOut Out, CancellationTokenSource InflightCts, CT Ct);
}
