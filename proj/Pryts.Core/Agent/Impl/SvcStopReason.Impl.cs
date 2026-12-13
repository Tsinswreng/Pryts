namespace Pryts.Core.Agent;

// 實現文件：只放 SvcStopReason 各成員的實現，聲明見 SvcStopReason.cs。

[Doc($$"""
{{nameof(SvcStopReason)}} 的實現。

*這幾個字串是對外協議*: 日誌、界面與 ACP 的 `stopReason` 都直接用它們，
改字等於改協議；故取值集中在這裡，且與 `AcpStopReason` 的映射表對齊。
""")]
public static partial class SvcStopReason {
	public static partial str EndTurn => "end_turn";
	public static partial str Cancelled => "cancelled";
	public static partial str MaxSteps => "max_steps";
	public static partial str MaxTokens => "max_tokens";
	public static partial str Refusal => "refusal";
	public static partial str Error => "error";

	public static partial str MapFromProvider(str? ProviderReason) {
		// 1: 供應商的停止原因是原樣字串，各家拼法不同（OpenAI 用 length／content_filter，
		//    有些兼容供應商用 max_tokens）。認得出的四類保留語義，其餘未知值退回 end_turn：
		//    協議只認得這幾個值，硬塞陌生字串會讓客戶端解析失敗；而「有沒有工具調用」仍由循環決定續不續步。
		return (ProviderReason?.Trim().ToLowerInvariant()) switch {
			null or "" => EndTurn,
			// 2: 自然結束與顯式取消。
			"stop" or "end_turn" or "end" => EndTurn,
			"cancelled" or "canceled" => Cancelled,
			// 3: 達到輸出上限：OpenAI 兼容協議叫 length，部分實現直接叫 max_tokens。
			"length" or "max_tokens" => MaxTokens,
			// 4: 內容被安全策略攔下。*選擇 refusal 而不是保留原值*：
			//    ACP 的 StopReason 有 refusal 這個語義（模型拒絕繼續），保留原值會變成客戶端不認得的字串；
			//    用 refusal 既保住「不是正常結束」這一事實，也在協議的合法取值內。
			"content_filter" => Refusal,
			// 5: 沒見過的原因：當成本步已結束，由循環依「是否還有工具調用」決定續不續步。
			_ => EndTurn,
		};
	}

	public static partial bool IsKnown(str Reason) {
		// 1: 與上面的取值一一對應；新增值時這裡會跟著被提醒（清單就在隔壁）。
		return Reason is "end_turn" or "cancelled" or "max_steps" or "max_tokens" or "refusal" or "error";
	}
}
