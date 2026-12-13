namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpStopReason)}} 的實現。")]
public partial class TestAcpStopReason {
	public partial void RegisterFromEngine() {
		this.AddTestCase(nameof(FromEngine_KnownReasons), FromEngine_KnownReasons!);
		this.AddTestCase(nameof(FromEngine_UnknownFallsBack), FromEngine_UnknownFallsBack!);
	}

	public partial Task<obj?> FromEngine_KnownReasons(obj? O) {
		var T = Assert.IsTrue;
		// 1: 四個已知原因; max_steps 在協議裡叫 max_turn_requests。
		T(AcpStopReason.FromEngine("end_turn") == AcpStopReason.EndTurn, "end_turn stays end_turn");
		T(AcpStopReason.FromEngine("cancelled") == AcpStopReason.Cancelled, "cancelled stays cancelled");
		T(AcpStopReason.FromEngine("max_tokens") == AcpStopReason.MaxTokens, "max_tokens stays max_tokens");
		T(AcpStopReason.FromEngine("max_steps") == AcpStopReason.MaxTurnRequests, "max_steps becomes max_turn_requests");
		// 2: 大小寫與前後空白不影響。
		T(AcpStopReason.FromEngine("  CANCELLED ") == AcpStopReason.Cancelled, "the reason is normalized");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> FromEngine_UnknownFallsBack(obj? O) {
		var T = Assert.IsTrue;
		// 1: 協議只有那幾個值; 認不出來就回 end_turn, 免得客戶端解析失敗。
		T(AcpStopReason.FromEngine(null) == AcpStopReason.EndTurn, "null is end_turn");
		T(AcpStopReason.FromEngine("") == AcpStopReason.EndTurn, "empty is end_turn");
		T(AcpStopReason.FromEngine("error") == AcpStopReason.EndTurn, "error falls back to end_turn");
		return Task.FromResult<obj?>(NIL);
	}
}
