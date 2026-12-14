namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Biz.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 JobOutputTool 的函數實現，聲明見 JobOutputTool.cs。
public partial class JobOutputTool {
	public partial JobOutputTool(SvcJobs Jobs) {
		this.Jobs = Jobs;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("job_id", out var JobId, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetI64("since", 0, out var Since, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetBool("wait", false, out var Wait, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (!A.TryGetI64("timeout_ms", DefaultWaitMs, out var TimeoutMs, out var E4)) {
			return ToolOuts.Err(E4!);
		}
		if (Since < 0) {
			return ToolOuts.Err("Argument `since` must be >= 0.");
		}
		if (TimeoutMs < 0) {
			return ToolOuts.Err("Argument `timeout_ms` must be >= 0; 0 waits until the job finishes.");
		}
		TimeoutMs = Math.Min(TimeoutMs, MaxWaitMs);

		// 2: 讀快照。等待逾時由管理器吸收，回傳當下狀態。
		var R = await Jobs.Read(Ctx.SessId, JobId, Since, Wait, TimeoutMs, Ct);
		if (!R.Found) {
			return ToolOuts.Err($"Job `{JobId}` was not found in this session.");
		}

		// 3: 組輸出。首行是狀態，讓模型不必另外呼叫 job_list 也知道任務是否結束。
		var Status = R.Running ? "running" : (R.TimedOut ? "timed-out" : "exited");
		var Sb = new StringBuilder();
		Sb.Append('[').Append(JobId).Append(' ').Append(Status)
			.Append(" exit=").Append(R.ExitCode?.ToString() ?? "null")
			.Append(" since=").Append(Since)
			.Append(" next=").Append(R.NextOffset)
			.Append(']').Append('\n');
		Sb.Append(R.Content);
		if (Sb.Length > 0 && Sb[^1] != '\n') {
			Sb.Append('\n');
		}
		if (R.OutputTruncated) {
			if (!str.IsNullOrWhiteSpace(R.SpillPath)) {
				Sb.Append(SvcSpill.MkNotice(new SvcSpill.SpillResult {
					Ok = true,
					Path = R.SpillPath,
					CharCount = R.SpillChars,
				})).Append('\n');
			} else {
				Sb.Append("[output truncated at the job buffer limit; spill file is not available]\n");
			}
		}
		if (Wait && R.Running) {
			Sb.Append("[still running after wait timeout]\n");
		}
		return ToolOuts.Ok(Sb.ToString());
	}
}
