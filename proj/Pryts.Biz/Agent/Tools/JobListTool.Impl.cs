namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 JobListTool 的函數實現，聲明見 JobListTool.cs。
public partial class JobListTool {
	public partial JobListTool(SvcJobs Jobs) {
		this.Jobs = Jobs;
	}

	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 參數只有可選項；仍先驗一遍，避免模型給出畸形 JSON 時靜默忽略。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return Task.FromResult(ToolOuts.Err(ArgErr!));
		}

		// 2: 只列本會話的任務。
		var Snapshot = Jobs.List(Ctx.SessId);
		if (Snapshot.Count == 0) {
			return Task.FromResult(ToolOuts.Ok("No background jobs in this session."));
		}

		var Sb = new StringBuilder();
		Sb.Append($"Background jobs ({Snapshot.Count}):\n");
		foreach (var J in Snapshot) {
			var Status = J.Running ? "running" : (J.TimedOut ? "timed-out" : "exited");
			var Started = DateTimeOffset.FromUnixTimeMilliseconds(J.StartedAtMs)
				.ToString("yyyy-MM-ddTHH:mm:sszzz");
			var Command = ToolOuts.TruncateLine(J.Command, MaxCommandChars).Replace('\n', ' ');
			Sb.Append(J.Id).Append('\t')
				.Append(Status).Append('\t')
				.Append("exit=").Append(J.ExitCode?.ToString() ?? "null").Append('\t')
				.Append("started=").Append(Started).Append('\t')
				.Append("output=").Append(J.OutputChars).Append("chars").Append('\t')
				.Append("command=").Append(Command).Append('\n');
		}
		return Task.FromResult(ToolOuts.Ok(Sb.ToString()));
	}
}
