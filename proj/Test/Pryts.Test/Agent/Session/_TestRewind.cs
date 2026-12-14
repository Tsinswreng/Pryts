namespace Pryts.Test.Agent.Session;

using Tsinswreng.CsTreeTest;

[Doc("""
會話改寫(截斷與刪除一整輪)的測試類。

*為何要真的寫檔*: 這些能力的关键在「原子重寫日誌」與「等引擎收尾」,
用記憶體假存儲測不到換名、寫鎖與 TurnEnd 的競態。
故本類用 `EngineTestKit` 的真存儲與真循環, 只把模型換成腳本化的假模型。
""")]
public partial class TestRewind : Tester {
	[Doc("掛上截斷、刪輪與取消的用例。")]
	public override void Init() {
		RegisterRewind();
	}
}
