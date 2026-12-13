namespace Pryts.Test.Agent.Mcp;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcMcpHost`: 把多個伺服器的工具掛進註冊表, 且單一失敗不拖垮其他。

*為何要這個層*: 工具註冊表是模型看得到的清單; 少了一個伺服器不該讓整份清單消失,
多了一個重名工具也不該悄悄覆蓋.
""")]
public partial class TestMcpTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterHost();

	[Doc("一個好伺服器加一個壞伺服器: 好的一樣掛上工具, 壞的只留警告。")]
	public partial Task<nil> Host_LoadsToolsIntoRegistry_IsolatesFailures(obj? O);

	[Doc("宿主釋放時要收掉全部子進程。")]
	public partial Task<nil> Host_Dispose_KillsAllChildren(obj? O);
}
