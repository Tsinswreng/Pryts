namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

// 本分片: 待辦工具經門面寫入的事件要被廣播（審查功-2 的回歸護欄）。
public partial class TestEvBroadcast {

	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterTodoWriteBroadcast();

	[Doc("引擎一輪內的 TodoWrite 調用, 其 Todo 事件要進日誌且被 Hub 廣播。")]
	public partial Task<nil> TodoWrite_EventIsBroadcastDuringTurn(obj? O);
}
