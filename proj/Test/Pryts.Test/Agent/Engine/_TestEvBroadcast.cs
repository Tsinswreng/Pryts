namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

[Doc($$"""
本測試類覆蓋「工具寫事件 → Follow 訂閱者收到」的跨層實時路徑（審查測-1／功-2）。

*爲何要它*: 310 例全綠仍漏掉 TodoWriteTool 旁路直連存儲的高嚴重度缺陷,
正是因為沒有一條用例同時跨「工具執行」與「事件廣播」兩層。
這裏用一個寫事件的假工具 + 引擎一輪, 斷言 Follow 訂閱者在輪內即時收到工具寫入的事件。
""")
]
public partial class TestEvBroadcast : Tester{
	public override void Init(){
		// 分片直接往本測試類的節點上掛用例。
		RegisterToolEvReach();
		RegisterTodoWriteBroadcast();
	}
}
