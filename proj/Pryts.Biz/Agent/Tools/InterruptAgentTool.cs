namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
中斷子智能體的工具（{{nameof(ToolNames.InterruptAgent)}}）。

*只中斷本會話的直接子*：先查 `ParentId`，避免模型用一個猜來的 id 去停掉別人的會話。
*已結束的子*：`Cancel` 在沒有進行中的輪時是空操作；本工具仍回成功，
因為「現在沒有在跑」正是呼叫方要的結果。

*權限*：只讀模式拒絕——中斷會改變另一個會話的執行狀態。
""")]
public partial class InterruptAgentTool : ITool {
	[Doc("會話服務；容器未註冊時為 null。")]
	public IAgentSvc? Agent {get;set;}

	[Doc("會話存儲；用來驗證目標是子會話。")]
	public ISessionStore? Store {get;set;}

	[Doc("構造子；兩個服務都可為 null。")]
	public partial InterruptAgentTool(IAgentSvc? Agent, ISessionStore? Store);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.InterruptAgent,
		Description = """
			Interrupt the current turn of a subagent spawned directly by this session. `agent_id` is the child session id (see `list_agents`). The tool verifies that the target's `ParentId` is this session, then calls `IAgentSvc.Cancel`; interrupting an already-finished subagent is a successful no-op. `reason` is optional and echoed back in the result. Returns an error for unknown ids, sessions that are not direct children, or when the session services are not registered. Rejected with IsError in read-only permission mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "agent_id": {
			      "type": "string",
			      "description": "Child session id, as returned by `subagent` or `list_agents`."
			    },
			    "reason": {
			      "type": "string",
			      "description": "Optional short reason, echoed back in the result."
			    }
			  },
			  "required": ["agent_id"]
			}
			""",
	};

	[Doc("執行一次中斷。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
