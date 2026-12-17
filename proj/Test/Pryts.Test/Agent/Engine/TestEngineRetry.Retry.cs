namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

// 本分片: 串流可重試失敗的整步重試（審查功-1）。
public partial class TestEngineRetry {

	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterRetry();

	[Doc("串流以可重試錯誤結束時, 引擎整步重試, 第二次成功則本輪正常完成。")]
	public partial Task<nil> Retry_RetryableError_RetriesWholeStep(obj? O);

	[Doc("不可重試的錯誤不重試, 直接走本輪錯誤路徑。")]
	public partial Task<nil> Retry_NonRetryable_NoRetry(obj? O);

	[Doc("可重試但超過上限時不再重試, 走錯誤路徑。")]
	public partial Task<nil> Retry_ExceedsLimit_Stops(obj? O);
}
