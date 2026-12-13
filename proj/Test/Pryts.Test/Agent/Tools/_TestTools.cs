namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
工具集的測試類主檔：只串各分片，不寫用例。

*為何必並行*：`bash` 與背景任務的用例會啟進程、等超時，且 `BashLocator` 的用例
會暫時改寫進程的 PATH；並行會互相干擾。整個測試類標為不可並行最省事。
""")]
public partial class TestTools : Tester {
	[Doc("掛上各分片。")]
	public override void Init() {
		TestNode.NonParallelizable = true;
		RegisterReadWriteEdit();
		RegisterGlobGrep();
		RegisterBashJobs();
		RegisterPermission();
		RegisterSkill();
		RegisterTodoWrite();
		RegisterSubagents();
		RegisterSpill();
		RegisterBashGate();
	}
}
