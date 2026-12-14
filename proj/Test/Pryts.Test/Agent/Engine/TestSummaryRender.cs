namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SessEvProjector.RenderForSummary` 的截斷規則。

*為何要單獨測*: 摘要品質的根因之一就是「只留結尾」把開頭的先前摘要砍掉；
這條規則現在收在投影端，是單一出口，必須被用例釘住。
""")]
public partial class TestAgentEngine {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterSummaryRender();

	[Doc("長度超限時保留頭尾、砍中段，並插入省略標記。")]
	public partial Task<nil> Render_Long_KeepsHeadAndTail(obj? O);

	[Doc("長度未超限時原樣返回，不加任何標記。")]
	public partial Task<nil> Render_Short_Unchanged(obj? O);

	[Doc("切點不得落在代理對中間：頭尾各留半個 emoji 會變成無效字元。")]
	public partial Task<nil> Render_DoesNotSplitSurrogatePairs(obj? O);
}
