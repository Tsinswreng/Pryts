namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

// 本分片: 排隊訊息的兩種時機與邊界。
public partial class TestMsgQueue {

	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterQueue();

	[Doc("會話忙時投遞 NextStep: 訊息在本步工具結果之後進入當前輪, 下一步請求就看得到。")]
	public partial Task<nil> Send_BusyNextStep_InsertedAfterTools(obj? O);

	[Doc("會話忙時投遞 NextTurn: 當前輪結束後訊息作爲新的一輪開跑。")]
	public partial Task<nil> Send_BusyNextTurn_StartsNewTurn(obj? O);

	[Doc("會話空閒時投遞: 立即開跑, 不排隊。")]
	public partial Task<nil> Send_Idle_RunsImmediately(obj? O);

	[Doc("輪被取消後佇列不續跑: 剩餘訊息以 cancelled 完成, 不再開新輪。")]
	public partial Task<nil> Send_CancelledTurn_DoesNotDrainQueue(obj? O);
}
