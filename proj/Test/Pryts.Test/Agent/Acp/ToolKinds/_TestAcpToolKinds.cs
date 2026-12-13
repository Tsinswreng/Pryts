namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpToolKinds)}}` 的測試類。

*為何要固定名字對分類的結果*: 客戶端靠 kind 選圖示與呈現方式;
規則改了卻沒人發現, 症狀是「某個工具忽然顯示成別的類型」。
""")]
public partial class TestAcpToolKinds : Tester {
	[Doc("掛上 `{{nameof(AcpToolKinds.FromToolName)}}` 與 `{{nameof(AcpToolKinds.ToWire)}}` 的用例。")]
	public override void Init() {
		RegisterFromToolName();
	}
}
