namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpServer)}}` 的端到端測試類: 用假的引擎與假的持久化層,
把整條連線(讀行、分派、事件投影、寫回應、取消、EOF)跑一遍。

*為何是端到端而不是只測處理器*: 協議的錯多半出在接縫上——
回應的 id 對不上、通知在回應之後才到、取消沒叫醒引擎、EOF 之後卡住。
只有把整條連線跑起來才看得到這些。
""")]
public partial class TestAcpServer : Tester {
	[Doc("掛上 `{{nameof(AcpServer.Run)}}` 的用例。")]
	public override void Init() {
		RegisterRun();
	}
}
