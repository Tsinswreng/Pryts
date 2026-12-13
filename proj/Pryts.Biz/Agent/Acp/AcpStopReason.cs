namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
停止原因的映射: 引擎的辭彙 → ACP 的 `stopReason`。

*為何要一個映射函數*: 兩邊的取值集合不同(引擎會回 `max_steps`, ACP 沒有這個值);
若不集中映射, 各處就會各自寫 `if`, 客戶端看到的停止原因遲早不一致。
*保守原則*: 認不出來的停止原因一律回 `end_turn`, 因為協議只有那幾個值,
硬塞一個不存在的值會讓客戶端直接解析失敗。
""")]
public static partial class AcpStopReason {
	[Doc("引擎回的「正常結束」。")]
	public const str EngineEndTurn = "end_turn";
	[Doc("引擎回的「被取消」。")]
	public const str EngineCancelled = "cancelled";
	[Doc("引擎回的「達到輸出上限」。")]
	public const str EngineMaxTokens = "max_tokens";
	[Doc("引擎回的「達到步數上限」。")]
	public const str EngineMaxSteps = "max_steps";

	[Doc("協議的「正常結束」。")]
	public const str EndTurn = "end_turn";
	[Doc("協議的「達到輸出上限」。")]
	public const str MaxTokens = "max_tokens";
	[Doc("協議的「達到輪次請求上限」。")]
	public const str MaxTurnRequests = "max_turn_requests";
	[Doc("協議的「模型拒絕繼續」。")]
	public const str Refusal = "refusal";
	[Doc("協議的「客戶端取消」。")]
	public const str Cancelled = "cancelled";

	[Doc("""
	把引擎的停止原因翻成協議值。

	#Prm[Reason][引擎回的字串; null 或空字串視為正常結束]
	#Rtn[協議的 stopReason 之一]
	""")]
	public static partial str FromEngine(str? Reason);
}
