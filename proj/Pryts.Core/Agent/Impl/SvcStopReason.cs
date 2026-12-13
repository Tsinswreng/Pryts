namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc($$"""
一輪的停止原因。取值是日誌與界面共用的穩定字串, 故集中在此, 不在各處寫字面量。

*為何是字串而不是枚舉*: {{nameof(IAgentSvc.Prompt)}} 的返回值就是這個字串,
ACP 與日誌都直接用它; 枚舉要序列化時再轉一層只會多一次映射。
""")]
public static partial class SvcStopReason {
	[Doc("模型這一步不再要求工具, 本輪自然結束。")]
	public static partial str EndTurn {get; }

	[Doc("用戶取消, 或上層的取消令牌被觸發。")]
	public static partial str Cancelled {get; }

	[Doc("達到 MaxSteps 保護上限。")]
	public static partial str MaxSteps {get; }

	[Doc("達到模型的輸出 token 上限; 供應商的 `length`／`max_tokens` 都映射到這裡。")]
	public static partial str MaxTokens {get; }

	[Doc("模型或供應商的安全策略拒絕繼續; 供應商的 `content_filter` 映射到這裡。")]
	public static partial str Refusal {get; }

	[Doc("請求或工具鏈路出現錯誤。")]
	public static partial str Error {get; }

	[Doc($$"""
	供應商給的停止原因(例如 length／content_filter)映射到本專案的值。

	*認得出就保留語義*: 自然結束、取消、輸出上限、內容被拒四類各自有對應值,
	其餘未知原因才退回 {{nameof(EndTurn)}}——寧可少一個陌生值, 也不要把整輪誤判成錯誤。

	#Prm[ProviderReason][供應商的原始停止原因; null／空字串代表沒給]
	#Rtn[本專案的停止原因]
	""")]
	public static partial str MapFromProvider(str? ProviderReason);

	[Doc("是否是本專案定義的停止原因之一。")]
	public static partial bool IsKnown(str Reason);
}
