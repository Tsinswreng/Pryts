namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 本分片: 工具經引擎門面寫入的事件, Follow 訂閱者要在輪內即時收到（審查測-1）。
public partial class TestEvBroadcast {

	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterToolEvReach();

	[Doc("工具在執行中經門面寫入的事件, Follow 訂閱者要即時收到——不等輪結束。")]
	public partial Task<nil> ToolEv_FollowReceivesWithinTurn(obj? O);

	[Doc("門面缺席（EvWriter=null）時工具降級到存儲: 只落盤、不廣播, 事件仍在日誌裏。")]
	public partial Task<nil> ToolEv_NullWriter_FallsBackToStore(obj? O);
}
