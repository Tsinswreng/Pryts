namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 JobKillTool 的函數實現，聲明見 JobKillTool.cs。
public partial class JobKillTool {
	public partial JobKillTool(SvcJobs Jobs) {
		this.Jobs = Jobs;
	}

	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return Task.FromResult(ToolOuts.Err(ArgErr!));
		}
		if (!A.TryGetStr("job_id", out var JobId, out var E1)) {
			return Task.FromResult(ToolOuts.Err(E1!));
		}
		if (!A.TryGetOptStr("reason", out var Reason, out var E2)) {
			return Task.FromResult(ToolOuts.Err(E2!));
		}

		// 2: 交給管理器；它負責會話隔離與整樹終止。
		var R = Jobs.Kill(Ctx.SessId, JobId);
		if (!R.Found) {
			return Task.FromResult(ToolOuts.Err(R.Message));
		}

		var Message = string.IsNullOrWhiteSpace(Reason)
			? R.Message
			: $"{R.Message} (reason: {Reason})";
		return Task.FromResult(ToolOuts.Ok(Message));
	}
}
