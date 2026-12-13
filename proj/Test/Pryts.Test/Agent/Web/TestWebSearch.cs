namespace Pryts.Test.Agent.Web;

using Pryts.Biz.Agent.Web;
using Pryts.Test.Agent.Llm;
using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcWebSearch` 與 `ToolWebSearch`: 結果頁解析、網址還原、條數上限與失敗映射。

*全部離線*: 結果頁由假處理器回放; 不連真的 DuckDuckGo。
""")]
public partial class TestWebTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterSearch();

	[Doc("標題、網址、摘要都要解析出來; 跳轉鏈與相對路徑都要還原成絕對網址。")]
	public partial Task<nil> Search_ParsesResults_UnwrapsAndResolvesUrls(obj? O);

	[Doc("沒有結果時要明確說「沒找到」, 而不是空字串。")]
	public partial Task<nil> Search_NoResults_ExplicitMessage(obj? O);

	[Doc("條數要夾在 [1, 上限] 之間。")]
	public partial Task<nil> Search_LimitClamped(obj? O);

	[Doc("非 2xx 要以工具錯誤回報。")]
	public partial Task<nil> Search_Non2xx_Error(obj? O);

	[Doc("造一個接上假處理器的搜尋器; 端點指向假位址。")]
	private static partial SvcWebSearch MkSearch(FakeHttpHandler Handler);
}
