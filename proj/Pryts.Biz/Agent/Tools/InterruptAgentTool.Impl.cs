namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 InterruptAgentTool 的函數實現，聲明見 InterruptAgentTool.cs。
public partial class InterruptAgentTool {
	public partial InterruptAgentTool(IAgentSvc? Agent, ISessionStore? Store) {
		this.Agent = Agent;
		this.Store = Store;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 權限。
		if (Ctx.Perm == EPermMode.ReadOnly) {
			return ToolOuts.Err(
				"Permission denied: the current permission mode is ReadOnly. "
				+ "Interrupting subagents requires Full mode."
			);
		}

		// 2: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("agent_id", out var AgentId, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetOptStr("reason", out var Reason, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (str.IsNullOrWhiteSpace(AgentId)) {
			return ToolOuts.Err("Argument `agent_id` must not be empty.");
		}
		if (Agent is null || Store is null) {
			return ToolOuts.Err(
				"Session services are not available; cannot interrupt a subagent."
			);
		}

		// 3: 驗證目標是本會話的直接子。避免模型用猜的 id 去停別的會話。
		SessMeta? Meta;
		try {
			Meta = await Store.Get(AgentId, Ct);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to read agent `{AgentId}`: {ex.Message}");
		}
		if (Meta is null) {
			return ToolOuts.Err($"Agent `{AgentId}` was not found.");
		}
		if (!string.Equals(Meta.ParentId, Ctx.SessId, StringComparison.Ordinal)) {
			return ToolOuts.Err(
				$"Agent `{AgentId}` is not a direct child of this session; refusing to interrupt it."
			);
		}

		// 4: 中斷。沒有進行中的輪時 `Cancel` 是空操作，仍算成功。
		Agent.Cancel(AgentId);
		var Message = $"Interrupted subagent `{AgentId}`.";
		if (!str.IsNullOrWhiteSpace(Reason)) {
			Message += $" (reason: {Reason})";
		}
		return ToolOuts.Ok(Message);
	}
}
