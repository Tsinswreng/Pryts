namespace Pryts.Test.Agent.Mcp;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `LocalClientBoot`: 載入／關閉 MCP 子進程的啟動流程。

*重點是「失敗不阻斷啟動」*: MCP 是加值功能, 壞掉只該留警告, 不該讓整個應用起不來。
""")]
public partial class TestMcpTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterLocalClientBoot();

	[Doc("正常路徑: 載入與關閉各呼叫一次。")]
	public partial Task<nil> Boot_LoadsAndStops(obj? O);

	[Doc("載入失敗要被吞成警告, 不得往上拋。")]
	public partial Task<nil> Boot_LoadFailure_Swallowed(obj? O);

	[Doc("關閉失敗要被吞成警告, 不得往上拋。")]
	public partial Task<nil> Boot_StopFailure_Swallowed(obj? O);

	[Doc("呼叫方取消時原樣往上拋 OperationCanceledException。")]
	public partial Task<nil> Boot_Cancel_Rethrows(obj? O);
}
