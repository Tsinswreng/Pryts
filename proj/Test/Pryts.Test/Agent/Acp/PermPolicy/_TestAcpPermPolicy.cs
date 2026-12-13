namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpPermPolicy)}}` 的測試類。

*為何要測*: 這是「只讀模式不會偷偷寫檔」的唯一依據; 判定反了就是安全事故。
""")]
public partial class TestAcpPermPolicy : Tester {
	[Doc("掛上 `{{nameof(AcpPermPolicy.Allows)}}` 的用例。")]
	public override void Init() {
		RegisterAllows();
	}
}
