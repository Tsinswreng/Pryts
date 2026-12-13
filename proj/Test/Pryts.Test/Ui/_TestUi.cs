namespace Pryts.Test.Ui;

using Tsinswreng.CsTreeTest;

[Doc("""
主窗體與左側會話清單的 ViewModel 測試。

*不建視圖*：本組只測 ViewModel 的狀態與命令，故不需要 Avalonia 的 Application／Dispatcher；
這樣測試在無界面環境也能跑。

*不可並行*：`AppCfg` 是全域靜態門面，其他測試可能也在讀寫它；
整個測試類序列化可避免互相污染。
""")]
public partial class TestUi : Tester {
	[Doc("掛上各分片。")]
	public override void Init() {
		TestNode.NonParallelizable = true;
		RegisterMainVm();
	}
}
