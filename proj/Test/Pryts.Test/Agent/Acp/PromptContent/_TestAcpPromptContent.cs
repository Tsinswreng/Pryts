namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpPromptContent)}}` 的測試類。

*為何要測*: 提示內容是客戶端唯一能影響模型輸入的地方;
接受聽不懂的內容塊等於靜默丟資料, 拒絕錯的又會讓正常客戶端用不了。
""")]
public partial class TestAcpPromptContent : Tester {
	[Doc("掛上 `{{nameof(AcpPromptContent.Parse)}}` 的用例。")]
	public override void Init() {
		RegisterParse();
	}
}
