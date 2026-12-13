using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

[Doc("""
無界面模式的測試類主檔：只把各分片掛起來，不寫用例。

分片：
- TestHeadlessArgs    命令列解析（不裝配任何服務）
- TestHeadlessOutput  事件 → 標準輸出／標準錯誤的格式

*為何不測真跑模型*: 那需要真的網路與金鑰；這一層能測的是「參數對不對」與
「輸出格式穩不穩」，兩者都與模型無關。
""")]
public partial class TestHeadless : Tester {
	public override void Init() {
		RegisterHeadlessArgs();
		RegisterHeadlessOutput();
	}
}
