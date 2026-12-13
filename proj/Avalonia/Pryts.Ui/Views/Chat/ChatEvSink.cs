namespace Pryts.Ui.Views.Chat;

using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
{{nameof(IAgentEvSink)}} 的界面實現：把回調轉成對 `VmChat` 的呼叫。

*為何要有這一層而不是讓 Vm 直接實現接口*: Vm 只該有「套用事件」這種語義方法；
把「排到 UI 線程、增量合批、氣泡生命週期」放在接收端，Vm 在測試裡就不必啟動 Avalonia。

*增量合批*: 文字增量每秒可達數十次，逐條排進 UI 隊列會讓小動作塞滿消息迴圈。
故先累積在緩衝區，每次調度只搬一次；開始、結束與已提交事件則立刻處理，
順序仍與事件到達順序一致（同一條 UI 隊列）。

*已提交事件不緩衝*: 它們的順序就是日誌順序，也必須與增量交錯正確，晚一步都可能讓
「完整回覆」先於「最後一段增量」出現。
""")]
public partial class ChatEvSink : IAgentEvSink {
	[Doc("所屬的對話區 Vm。")]
	public VmChat Owner { get; set; }

	[Doc("本輪所屬的會話 id；使用者中途切走會話後，殘留的增量不能再貼到新會話上。")]
	public str SessId { get; set; } = "";

	[Doc("待搬的正文增量。")]
	readonly StringBuilder _Text = new();

	[Doc("待搬的思考增量。")]
	readonly StringBuilder _Thinking = new();

	[Doc("保護兩個緩衝區；回調可能來自不同執行緒。")]
	readonly object _Lock = new();

	[Doc("是否已排了一次搬運；用整數而不是 bool 是因為要在執行緒間原子地搶。")]
	i32 _FlushScheduled;

	[Doc("建構子；Owner 與會話 id 都不可為空。")]
	public partial ChatEvSink(VmChat Owner, str SessId);

	[Doc("本輪是否仍屬於當前顯示的會話。")]
	private partial bool IsCurrent();

	[Doc("#See[{{nameof(IAgentEvSink.OnEv)}}]")]
	public partial Task OnEv(SessEv Ev, CT Ct);

	[Doc("#See[{{nameof(IAgentEvSink.OnDelta)}}]")]
	public partial Task OnDelta(AgentDelta Delta, CT Ct);

	[Doc("立刻把緩衝區搬到 UI；可重複呼叫，沒有內容時是空操作。")]
	public partial void FlushNow();

	[Doc("安排一次搬運；已經排過就不再重複排，等於把這段期間的增量合成一批。")]
	private partial void QueueFlush();
}
