namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpStopReason)}}` 的測試類。

*為何要測*: 停止原因寫錯, 客戶端會把「被取消」顯示成「正常結束」,
使用者就不知道是自己按了停止。
""")]
public partial class TestAcpStopReason : Tester {
	[Doc("掛上 `{{nameof(AcpStopReason.FromEngine)}}` 的用例。")]
	public override void Init() {
		RegisterFromEngine();
	}
}
