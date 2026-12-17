namespace Pryts.Core.Agent;

using System.Threading.Channels;

// 實現文件：只放 AgentMsgQueue 的函數實現，聲明見 AgentMsgQueue.cs。

public partial class AgentMsgQueue {
	public partial void Enqueue(MsgQueueItem Item, EMsgSlot Slot) {
		// 無界 Channel 的 TryWrite 不會失敗; 寫入即完成排隊, 何時被消費由驅動循環決定。
		(Slot == EMsgSlot.NextStep ? NextStepCh : NextTurnCh).Writer.TryWrite(Item);
	}

	public partial IList<MsgQueueItem> DrainNextStep() {
		List<MsgQueueItem> R = [];
		// TryRead 失敗即佇列空; 一次排空, 保證同一批補充指示在同一個步邊界全部生效。
		while (NextStepCh.Reader.TryRead(out var Item)) {
			R.Add(Item);
		}
		return R;
	}

	public partial MsgQueueItem? TryTakeNextTurn() {
		// 一次只取一條: 一條訊息對應一輪, 批量取會讓「下一輪」的語義變成「下一批」。
		return NextTurnCh.Reader.TryRead(out var Item) ? Item : null;
	}

	public partial MsgQueueItem? TryTakeNextForTurn() {
		// 滯留的 NextStep 項錯過了本輪全部步邊界（例如最後一步沒有工具調用）:
		// 照 dsh 的做法回到輪級——作爲下一輪的輸入補投遞, 而不是丟掉。
		if (NextStepCh.Reader.TryRead(out var Step)) {
			return Step;
		}
		return NextTurnCh.Reader.TryRead(out var Turn) ? Turn : null;
	}

	public partial bool IsEmpty() {
		return NextStepCh.Reader.Count == 0 && NextTurnCh.Reader.Count == 0;
	}
}
