namespace Pryts.Biz.Agent.Mcp;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
把 MCP 伺服器的一個工具包成 {{nameof(ITool)}}。

*名稱加前綴*: 兩個伺服器可能都有 `search`; 掛進註冊表的名字由
{{nameof(McpToolName.Mk)}} 統一加前綴與清洗。

*參數 Schema 原樣透傳*: 伺服器給的 `inputSchema` 已經是 JSON Schema,
本層不改寫; 模型看到的工具形狀與伺服器自己宣告的一致。

*權限*: 伺服器工具可能有副作用(寫檔、發郵件、執行命令), 本層無從得知,
故只讀模式下保守拒絕——寧可少用, 不可讓 MCP 繞過權限模式。
""")]
public partial class McpTool : ITool{
	[Doc("伺服器名; 只用於錯誤訊息與除錯。")]
	public str ServerName {get;}

	[Doc("伺服器回報的工具資訊(名字、說明、參數 Schema)。")]
	public McpToolInfo Info {get;}

	[Doc("所屬的客戶端; 呼叫時用它發請求。")]
	public SvcMcpClient Client {get;}

	[Doc("工具的靜態聲明; 名稱已加前綴, Schema 原樣透傳。")]
	public ToolDef Def {get;}

	[Doc($$"""
	建立工具包裝。
	#Prm[{{nameof(ServerName)}}][伺服器名。]
	#Prm[{{nameof(Info)}}][伺服器回報的工具資訊。]
	#Prm[{{nameof(Client)}}][已連上的客戶端。]
	""")]
	public partial McpTool(str ServerName, McpToolInfo Info, SvcMcpClient Client);

	[Doc("執行一次工具調用; 參數原樣轉給伺服器。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
