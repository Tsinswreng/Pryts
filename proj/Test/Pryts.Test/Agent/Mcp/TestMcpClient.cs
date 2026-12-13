namespace Pryts.Test.Agent.Mcp;

using Pryts.Biz.Agent.Mcp;
using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcMcpClient`: 握手、列工具、呼工具、通知、啟動失敗與回收。

*假伺服器*: 本機 bash 起的一段腳本; 不連外網、不裝任何東西。
""")]
public partial class TestMcpTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterClient();

	[Doc("initialize 之後 tools/list 要列出伺服器宣告的兩個工具。")]
	public partial Task<nil> Client_InitializeAndListTools(obj? O);

	[Doc("tools/call 成功時要回 content 的文字。")]
	public partial Task<nil> Client_CallTool_ReturnsText(obj? O);

	[Doc("伺服器標了 isError 時要回失敗的工具結果, 不拋例外。")]
	public partial Task<nil> Client_CallTool_IsError_ReturnsErr(obj? O);

	[Doc("伺服器主動發的通知要記錄下來, 且不影響後續請求。")]
	public partial Task<nil> Client_RecordsServerNotification(obj? O);

	[Doc("命令不存在時要拋出可操作的啟動錯誤。")]
	public partial Task<nil> Client_StartFailure_Throws(obj? O);

	[Doc("釋放客戶端要連同子進程一起回收。")]
	public partial Task<nil> Client_Dispose_KillsChildProcess(obj? O);

	[Doc("工具名要加伺服器前綴, 參數 Schema 要原樣透傳。")]
	public partial Task<nil> Tool_NamePrefixed_SchemaPassThrough(obj? O);

	[Doc("只讀模式下 MCP 工具要被拒絕(副作用未知)。")]
	public partial Task<nil> Tool_ReadOnly_Blocked(obj? O);

	[Doc("起一個客戶端連上本機假伺服器; 呼叫方負責釋放。")]
	private static partial Task<SvcMcpClient> StartClient(FakeMcpServer Server);

	[Doc("進程是否還活著; 已結束或不存在時回 false。")]
	private static partial bool ProcessAlive(i32 Pid);
}
