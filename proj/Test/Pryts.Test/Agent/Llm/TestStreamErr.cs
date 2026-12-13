namespace Pryts.Test.Agent.Llm;

using Pryts.Core.Llm;
using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcLlmOpenAi.Stream` 的失敗分類: HTTP 狀態、連線、超時、內容拒絕、配置缺失與取消。

*為何每種失敗都要分成 Error 片段*: 引擎只認 Done 與 Error 兩種終態;
分類若丟失, 引擎就分不出「該重試」與「該停」。
""")]
public partial class TestLlmOpenAi{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterErr();

	[Doc("401 是認證問題, 不可重試, 且 ErrMsg 要帶狀態碼。")]
	public partial Task<nil> Http_Unauthorized_NotRetryable(obj? O);

	[Doc("429 是限流, 可重試。")]
	public partial Task<nil> Http_TooManyRequests_Retryable(obj? O);

	[Doc("5xx 是服務端故障, 可重試。")]
	public partial Task<nil> Http_ServerError_Retryable(obj? O);

	[Doc("串流中途斷開要成為可重試的網路錯誤。")]
	public partial Task<nil> Stream_Interrupted_NetworkErr(obj? O);

	[Doc("內容政策拒絕是終態, 不可重試。")]
	public partial Task<nil> ContentFilter_Refused_NotRetryable(obj? O);

	[Doc("連線階段就失敗時, 也要成為可重試的網路錯誤。")]
	public partial Task<nil> Network_Throw_Retryable(obj? O);

	[Doc("缺 API 金鑰時直接回不可重試的配置錯誤, 且不發請求。")]
	public partial Task<nil> Config_MissingApiKey_NoRequest(obj? O);

	[Doc("取消時拋 OperationCanceledException, 而不是吐 cancelled 的 Done。")]
	public partial Task<nil> Cancel_ThrowsOperationCanceled(obj? O);

	[Doc("空閒超時要成為可重試的超時錯誤。")]
	public partial Task<nil> Timeout_ErrorRetryable(obj? O);

	[Doc("跑一次只有一條響應的請求, 取回那條 Error 片段; 沒有 Error 時讓用例失敗。")]
	private static partial Task<LlmChunk> CollectErr(FakeHttpResp Resp);
}
