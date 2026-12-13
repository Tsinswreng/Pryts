namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcLlmOpenAi.Stream` 的重試策略。

*重試的兩條硬規則*: 只有「還沒吐出任何片段」的失敗才重試; 吐過片段一律以 Error 結束,
否則重試會在介面上留下重複內容。
""")]
public partial class TestLlmOpenAi{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterRetry();

	[Doc("先 429 再成功: 重試一次後正常結束, 且文字只出現一次。")]
	public partial Task<nil> Retry_ThenSuccess_SingleText(obj? O);

	[Doc("重試次數用完後, 以最後一次失敗的 Error 結束。")]
	public partial Task<nil> Retry_Exhausted_ReturnsError(obj? O);

	[Doc("已經吐出增量後斷線: 不得重試, 文字只出現一次。")]
	public partial Task<nil> Retry_AfterDelta_NoDuplicateText(obj? O);
}
