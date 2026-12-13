namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpEvProjector)}}` 的測試類主檔。

*為何這是重點*: 事件投影錯了, 客戶端看到的就是錯的對話內容——
文字重複、工具卡永遠轉圈、用量對不上, 而且都不會拋異常。
""")]
public partial class TestAcpEvProjector : Tester {
	[Doc("掛上 `{{nameof(AcpEvProjector.ProjectDelta)}}` 與 `{{nameof(AcpEvProjector.ProjectEv)}}` 的用例。")]
	public override void Init() {
		RegisterProject();
	}
}
