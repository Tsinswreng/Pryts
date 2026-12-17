namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

[Doc($$"""
排隊訊息的用例（審查需-2）: {{nameof(Pryts.Core.Agent.IAgentSvc.Send)}} 的兩種插入時機。

*覆蓋面*: 忙時 NextStep（本步工具後插入當前輪）、忙時 NextTurn（整輪結束後開新輪）、
空閒時立即開跑、取消的輪不續跑佇列。
""")
]
public partial class TestMsgQueue : Tester{
	public override void Init(){
		RegisterQueue();
	}
}
