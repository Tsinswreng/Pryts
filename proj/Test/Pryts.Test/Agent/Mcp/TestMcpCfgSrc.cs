namespace Pryts.Test.Agent.Mcp;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcMcpCfgSrc`: 把 `KeysAppCfg.McpServers` 的 JSON 解析成伺服器清單。

*全部記憶體*: 用 `DictCfgReader` 當配置源, 不碰檔案系統。
""")]
public partial class TestMcpTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterMcpCfgSrc();

	[Doc("空陣列等於「不掛任何 MCP 伺服器」, 且不算警告。")]
	public partial Task<nil> CfgSrc_EmptyArray_NoServers(obj? O);

	[Doc("正常清單要逐欄解析: name／command／args／cwd／env。")]
	public partial Task<nil> CfgSrc_ParsesServers(obj? O);

	[Doc("壞 JSON 回空清單並記警告, 不拋例外。")]
	public partial Task<nil> CfgSrc_BrokenJson_EmptyWithWarning(obj? O);

	[Doc("缺欄位與型別不對的項目要容忍: 缺的當空, 非物件的跳過。")]
	public partial Task<nil> CfgSrc_MissingFields_Tolerated(obj? O);

	[Doc("根不是陣列時回空清單並記警告。")]
	public partial Task<nil> CfgSrc_NotArray_EmptyWithWarning(obj? O);

	[Doc("每次取清單都重讀配置; 上一次的警告不會殘留。")]
	public partial Task<nil> CfgSrc_ReReadsAndClearsWarnings(obj? O);

	[Doc("用給定的 JSON 造一個清單來源。")]
	private static partial Pryts.Biz.LocalClient.Infra.Cfg.SvcMcpCfgSrc MkSrc(str Json);
}
