namespace Pryts.Core.Agent;

using System.Threading.Channels;
using Tsinswreng.CsCore;

[Doc($$"""
排隊中的一條用戶訊息（審查需-2）。

*{{nameof(Done)}} 的語義*: 呼叫端 {{nameof(IAgentSvc.Send)}} 拿到的就是它的 Task——
在「消費這條訊息的那一輪」結束時以該輪停止原因完成。
訊息一直沒被消費（例如取消後無人再投遞）時 Task 不會完成, 呼叫端不該對它做無限等待。
""")]
public class MsgQueueItem {
	[Doc("要投遞的提示。")]
	public PromptReq Req { get; set; } = null!;

	[Doc("投遞者的事件接收端; 輪結束通知（TurnEnd 廣播已經走 Hub）主要由它收增量與本輪事件, 可爲 null。")]
	public IAgentEvSink? Sink { get; set; }

	[Doc("這條訊息的完成信號; 引擎在消費它的那輪結束時設結果。")]
	public TaskCompletionSource<str> Done { get; set; } =
		new(TaskCreationOptions.RunContinuationsAsynchronously);
}

[Doc($$"""
一個會話的待投遞訊息佇列（審查需-2, 語義照 dsh 的 inbox 兩條隊列）。

*兩條隊列的分工*: {{nameof(EMsgSlot.NextStep)}} 的項在「當前步工具結果寫完後」插入當前輪
（下一步模型請求即看到, 用戶可以在模型工作時補充指示）;
{{nameof(EMsgSlot.NextTurn)}} 的項在「當前輪結束後」作為新的一輪開跑。
*為何在記憶體而不落日誌*: 訊息在被消費的那一刻才寫 UserMsg 事件——排隊只是投遞意圖,
還不是會話裏發生過的事實; 事實仍然只從日誌重建。
*取消與出錯不續跑*: 輪以 cancelled／error 結束時驅動循環停止, 剩餘項留在佇列等下一次投遞。
""")]
public partial class AgentMsgQueue {
	[Doc("NextStep 隊列; 消費點是當前步的工具結果之後。")]
	readonly Channel<MsgQueueItem> NextStepCh = Channel.CreateUnbounded<MsgQueueItem>(
		new UnboundedChannelOptions { SingleReader = false, SingleWriter = false }
	);

	[Doc("NextTurn 隊列; 消費點是整輪結束之後。")]
	readonly Channel<MsgQueueItem> NextTurnCh = Channel.CreateUnbounded<MsgQueueItem>(
		new UnboundedChannelOptions { SingleReader = false, SingleWriter = false }
	);

	[Doc("把一條訊息排進指定時機的隊列。")]
	public partial void Enqueue(MsgQueueItem Item, EMsgSlot Slot);

	[Doc($$"""
	取走全部 NextStep 項（輪開始與每步工具結果之後各呼叫一次）。
	#Rtn[按到達順序的項; 沒有時爲空清單。]
	""")]
	public partial IList<MsgQueueItem> DrainNextStep();

	[Doc($$"""
	取走一條 NextTurn 項（驅動循環要開新輪時呼叫, 一次一輪只取一條）。
	#Rtn[最早到達的項; 佇列空時回 null。]
	""")]
	public partial MsgQueueItem? TryTakeNextTurn();

	[Doc($$"""
	爲「下一輪」認領一條訊息: 優先給錯過步邊界的滯留 {{nameof(EMsgSlot.NextStep)}} 項
	（照 dsh, 輪結束後回到輪級補投遞）, 沒有再取真正的 {{nameof(EMsgSlot.NextTurn)}} 項。
	#Rtn[要認領的項; 兩條隊列都空時回 null。]
	""")]
	public partial MsgQueueItem? TryTakeNextForTurn();

	[Doc("兩條隊列是否都空。")]
	public partial bool IsEmpty();
}
