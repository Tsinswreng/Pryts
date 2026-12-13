namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片測 `{{nameof(AcpPermPolicy.Allows)}}`。")]
public partial class TestAcpPermPolicy {
	[Doc("掛上用例。")]
	public partial void RegisterAllows();

	[Doc("完全權限模式放行全部工具分類。")]
	public partial Task<obj?> Allows_FullAllowsEverything(obj? O);

	[Doc("只讀模式只放行讀取類, 寫入／命令／未知一律拒絕。")]
	public partial Task<obj?> Allows_ReadOnlyDeniesWritesAndCommands(obj? O);
}
