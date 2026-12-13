namespace Pryts.Test.Agent.Llm;

using Pryts.Core.Llm;
using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcLlmOpenAi.Stream` 的正常映射: 文字、思考、工具調用分片、用量與結束原因。

*為何正常路徑單獨一檔*: 這些用例斷言的是「片段序列對不對」;
失敗分類與重試在各自的檔案裡, 混淆在一起就看不出是哪一層壞了。
""")]
public partial class TestLlmOpenAi{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterStream();

	[Doc("純文字增量要按到達順序拼接, 空增量不得產生片段。")]
	public partial Task<nil> Text_ChunksInOrder(obj? O);

	[Doc("思考增量走 Thinking 片段, 與正文分開。")]
	public partial Task<nil> Thinking_MappedSeparately(obj? O);

	[Doc("單一工具調用要能累積出完整參數與標識。")]
	public partial Task<nil> ToolCall_SingleAccumulates(obj? O);

	[Doc("多個工具調用並行時按 index 各自累積, 不得串味。")]
	public partial Task<nil> ToolCalls_ParallelAccumulate(obj? O);

	[Doc("用量片段要帶出三項 token 數, 且排在 Done 之前。")]
	public partial Task<nil> Usage_ReportedBeforeDone(obj? O);

	[Doc("供應商沒給 finish_reason 時, 串流結束仍要補一條 Done。")]
	public partial Task<nil> Done_WithoutFinishReason(obj? O);

	[Doc("DeepSeek 直連的快取命中欄位(`prompt_cache_hit_tokens`)要認得。")]
	public partial Task<nil> Usage_CacheHit_DeepSeekStyle(obj? O);

	[Doc("OpenAI 兼容網關的巢狀快取欄位(`prompt_tokens_details.cached_tokens`)要認得。")]
	public partial Task<nil> Usage_CacheHit_OpenAiStyleDetails(obj? O);

	[Doc("造一條只有一條用戶消息的請求; 模型名留空, 走配置的預設值。")]
	private static partial LlmReq MkUserReq(str Text);
}
