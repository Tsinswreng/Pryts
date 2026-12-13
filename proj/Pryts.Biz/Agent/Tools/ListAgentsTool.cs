namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
列出子智能體的工具（{{nameof(ToolNames.ListAgents)}}）。

*範圍*：只列本會話直接派出的子（`ParentId` 等於本會話），不列孫輩，
避免一次把整棵樹倒給模型；要看更深就進那個子會話再列。

*狀態怎麼來*：會話服務沒有「查詢是否在跑」的方法，故按事件日誌推：
最後一條 `TurnStart` 之後沒有 `TurnEnd` 就是 `running`；`Err` 為 `error`；
其餘為 `idle`。這是近似值，但足夠讓模型決定要不要等待或中斷。

*權限*：只讀模式仍放行——只是讀清單。
""")]
public partial class ListAgentsTool : ITool {
	[Doc("會話存儲；容器未註冊時為 null。")]
	public ISessionStore? Store {get;set;}

	[Doc("構造子；存儲可為 null。")]
	public partial ListAgentsTool(ISessionStore? Store);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.ListAgents,
		Description = """
			List the subagents spawned directly by this session (children whose `ParentId` is this session; grandchildren are not included). Each line is TAB-separated: session id, title (or `(untitled)`), status (`running`, `idle`, `error`, or a subagent-reported state), working directory, and last-updated time in ISO-8601. Status is derived from the child's event log: a `TurnStart` without a following `TurnEnd` is `running`; the last `Err` is `error`; otherwise `idle`. Returns `No subagents in this session.` when there are none. Allowed in read-only mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {}
			}
			""",
	};

	[Doc("執行一次列出。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
