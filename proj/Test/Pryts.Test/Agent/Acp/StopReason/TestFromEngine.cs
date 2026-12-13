namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片測 `{{nameof(AcpStopReason.FromEngine)}}`。")]
public partial class TestAcpStopReason {
	[Doc("掛上用例。")]
	public partial void RegisterFromEngine();

	[Doc("引擎的四個已知停止原因各自映射到協議值。")]
	public partial Task<obj?> FromEngine_KnownReasons(obj? O);

	[Doc("空值與未知值退回 end_turn, 不寫出不存在的協議值。")]
	public partial Task<obj?> FromEngine_UnknownFallsBack(obj? O);
}
