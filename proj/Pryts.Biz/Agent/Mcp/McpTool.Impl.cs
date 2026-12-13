//Impl: 聲明見 McpTool.cs。
namespace Pryts.Biz.Agent.Mcp;

using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

public partial class McpTool{
	public partial McpTool(str ServerName, McpToolInfo Info, SvcMcpClient Client){
		this.ServerName = ServerName;
		this.Info = Info;
		this.Client = Client;

		// 名字在前綴裡帶上伺服器: 模型看到 `mcp__github__search` 就知道是哪個伺服器的工具。
		Def = new ToolDef{
			Name = McpToolName.Mk(Client.Opt.ToolPrefix, ServerName, Info.Name, Client.Opt.ToolNameMaxLen),
			Description = Info.Description,
			ParamsSchemaJson = Info.InputSchemaJson,
		};
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct){
		// 權限先於一切: 伺服器工具可能寫檔或執行命令, 本層無法逐個判斷, 只讀模式下保守拒絕。
		if(Ctx.Perm == EPermMode.ReadOnly){
			return ToolOuts.Err(
				$"Permission denied: MCP tool `{Info.Name}` on server `{ServerName}` may have side effects; "
				+ "it is blocked in read-only mode. Switch to full permission mode to use it."
			);
		}
		return await Client.CallToolAsync(Info.Name, Call.ArgsJson, Ct).ConfigureAwait(false);
	}
}
