namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("{{nameof(AcpStopReason)}} 的實現。")]
public static partial class AcpStopReason {
	public static partial str FromEngine(str? Reason) {
		// 1: 空值代表引擎沒特別說, 那就是正常結束。
		if (string.IsNullOrWhiteSpace(Reason)) {
			return EndTurn;
		}
		// 2: 逐值對應; 引擎自己的字典見實現方(循環)的約定, 這裡只認已約定的幾個。
		return Reason.Trim().ToLowerInvariant() switch {
			EngineEndTurn => EndTurn,
			EngineCancelled => Cancelled,
			EngineMaxTokens => MaxTokens,
			EngineMaxSteps => MaxTurnRequests,
			Refusal => Refusal,
			// 3: 其餘(含 error、未知值)一律當正常結束: 協議沒有「失敗」這個停止原因,
			//    真正的失敗由 prompt 回應的 JSON-RPC 錯誤表達。
			_ => EndTurn,
		};
	}
}
