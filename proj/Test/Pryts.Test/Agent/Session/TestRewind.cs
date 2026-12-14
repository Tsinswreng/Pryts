namespace Pryts.Test.Agent.Session;

using Tsinswreng.CsTreeTest;

[Doc("""
`ISessionStore` 的日誌重寫與 `IAgentSvc` 的會話改寫能力。

覆蓋兩層:
1. 存儲層: 截斷到指定事件之前、刪除一段事件、找不到 id 時不改動。
2. 引擎層: 改寫前會取消並等收尾、改寫後歷史只剩前段、DeleteTurn 只影響那一輪。
""")]
public partial class TestRewind {
	[Doc("掛上本類的用例。")]
	public partial void RegisterRewind();

	[Doc("存儲層: 截斷後只剩前段, 且 UpdatedAt 更新。")]
	public partial Task<nil> Store_TruncateBefore_KeepsPrefix(obj? O);

	[Doc("存儲層: 分界事件不存在時不改動日誌。")]
	public partial Task<nil> Store_TruncateBefore_UnknownId_NoChange(obj? O);

	[Doc("存儲層: 刪除一段事件不影響前後。")]
	public partial Task<nil> Store_DeleteRange_RemovesOnlyRange(obj? O);

	[Doc("引擎層: 改寫會取消在跑的輪並等它收尾。")]
	public partial Task<nil> Agent_Rewind_CancelsRunningTurn(obj? O);

	[Doc("引擎層: Rewind 之後歷史只剩前段, 未知事件回明確錯誤。")]
	public partial Task<nil> Agent_Rewind_TruncatesHistory(obj? O);

	[Doc("引擎層: DeleteTurn 只刪那一輪, 前後輪保留。")]
	public partial Task<nil> Agent_DeleteTurn_RemovesOnlyThatTurn(obj? O);

	[Doc("引擎層: 給的不是 TurnStart 時回明確錯誤, 且不改日誌。")]
	public partial Task<nil> Agent_DeleteTurn_NotTurnStart_Throws(obj? O);

	[Doc("引擎層: 中間輪沒有 TurnEnd 時, 刪它不能動到後面的輪。")]
	public partial Task<nil> Agent_DeleteTurn_MissingEnd_StopsBeforeNextTurn(obj? O);

	[Doc("引擎層: 最後一輪沒有 TurnEnd 時, 刪到日誌結尾。")]
	public partial Task<nil> Agent_DeleteTurn_MissingEnd_LastTurn_RemovesToEnd(obj? O);

	[Doc("引擎層: 等收尾超過上限時回明確錯誤, 不無限等。")]
	public partial Task<nil> Agent_CancelAndWaitIdle_Timeout(obj? O);

	[Doc("引擎層: RewindTurn 會把該輪 TurnStart 一起移除。")]
	public partial Task<nil> Agent_RewindTurn_RemovesTurnStart(obj? O);

	[Doc("引擎層: RewindTurn 找不到該輪時回明確錯誤。")]
	public partial Task<nil> Agent_RewindTurn_UnknownStart_Throws(obj? O);
}
