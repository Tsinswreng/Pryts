namespace Pryts.Biz.Agent.Tools;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 BashTool 的函數實現，聲明見 BashTool.cs。
public partial class BashTool {
	public partial BashTool(SvcJobs Jobs) {
		this.Jobs = Jobs;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 權限先於一切。只讀模式不執行任何命令。
		if (Ctx.Perm == EPermMode.ReadOnly) {
			return ToolOuts.Err(
				"Permission denied: the current permission mode is ReadOnly. "
				+ "Executing commands requires Full mode."
			);
		}

		// 2: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("command", out var Command, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetI64("timeout_ms", DefaultTimeoutMs, out var TimeoutMs, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetBool("run_in_background", false, out var RunInBackground, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (TimeoutMs < 0) {
			return ToolOuts.Err("Argument `timeout_ms` must be >= 0; 0 disables the timeout.");
		}
		TimeoutMs = Math.Min(TimeoutMs, MaxTimeoutMs);

		// 3: 找 bash。Windows 上找不到就回可操作的說明，不退化成 cmd。
		if (!BashLocator.TryFind(out var BashPath, out var BErr)) {
			return ToolOuts.Err(BErr!);
		}

		// 4: 工作目錄必須存在，否則進程起不來且錯誤訊息會很含糊。
		if (!Directory.Exists(Ctx.Cwd)) {
			return ToolOuts.Err($"Session working directory does not exist: {Ctx.Cwd}");
		}

		// 5: 背景模式只負責起進程，輸出由管理器持續收集。
		if (RunInBackground) {
			try {
				var Id = Jobs.Start(Ctx.SessId, Command, Ctx.Cwd, BashPath, TimeoutMs);
				return ToolOuts.Ok(
					$"Started background job `{Id}`. "
					+ "Use `job_output` to read its output (with `since` for incremental reads) and `job_kill` to stop it."
				);
			} catch (Exception ex) when (
				ex is Win32Exception
				or InvalidOperationException
				or IOException
			) {
				return ToolOuts.Err($"Failed to start background bash: {ex.Message}");
			}
		}

		// 6: 前台模式：同步收集輸出，等退出或超時。
		return await RunForeground(Command, Ctx.Cwd, BashPath, TimeoutMs, Ctx.SessId, Ct);
	}

	[Doc("前台執行：合併輸出、等退出、超時殺整棵進程樹。")]
	async Task<ToolOut> RunForeground(
		str Command
		,str Cwd
		,str BashPath
		,i64 TimeoutMs
		,str SessId
		,CT Ct
	) {
		var Psi = new ProcessStartInfo {
			FileName = BashPath,
			WorkingDirectory = Cwd,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true,
		};
		Psi.ArgumentList.Add("-c");
		Psi.ArgumentList.Add(Command);

		var Buf = new OutputBuf();
		using var Proc = new Process { StartInfo = Psi };

		// 1: 先掛事件再啟動，否則短命命令的輸出可能在掛上之前就結束。
		Proc.OutputDataReceived += (_, E) => {
			if (E.Data is not null) {
				AppendCapped(Buf, E.Data);
			}
		};
		Proc.ErrorDataReceived += (_, E) => {
			if (E.Data is not null) {
				AppendCapped(Buf, E.Data);
			}
		};

		try {
			Proc.Start();
		} catch (Exception ex) when (
			ex is Win32Exception
			or InvalidOperationException
			or IOException
		) {
			return ToolOuts.Err($"Failed to start bash `{BashPath}`: {ex.Message}");
		}
		Proc.BeginOutputReadLine();
		Proc.BeginErrorReadLine();

		// 2: 等退出；有超時就與延時任務賽跑。
		var ExitTask = Proc.WaitForExitAsync(Ct);
		var TimedOut = false;

		try {
			if (TimeoutMs > 0) {
				var DelayTask = Task.Delay(TimeSpan.FromMilliseconds(TimeoutMs), Ct);
				var Done = await Task.WhenAny(ExitTask, DelayTask);
				if (Done != ExitTask) {
					// 延時先到不等於真的超時：進程可能剛好在同一刻結束。
					// 取消不在此處理；讓下面的 await 把 OCE 原樣拋出，引擎才知道是被取消。
					if (!Ct.IsCancellationRequested && !Proc.HasExited) {
						TimedOut = true;
						KillTree(Proc);
					}
				}
			}

			// 3: 等進程真的結束。用異步等待，不阻塞 UI 執行緒；
			//    孫進程仍持有管道時最多等 5 秒，之後用目前收到的輸出收尾。
			try {
				await ExitTask.WaitAsync(TimeSpan.FromSeconds(5));
			} catch (TimeoutException) {
				// 管道仍被孫進程持有；不要無限等，輸出已足夠回報。
			}
		} catch (OperationCanceledException) {
			// 取消一律殺整棵進程樹，再把取消原樣丟回引擎；
			// 吞成一般 ToolOut 會讓引擎以為工具正常結束而多跑一步。
			KillTree(Proc);
			try {
				await ExitTask.WaitAsync(TimeSpan.FromSeconds(5));
			} catch (Exception ex) when (ex is TimeoutException or OperationCanceledException) {
				// 進程已殺；等待只是為了收尾輸出，逾時或再次取消都不影響。
			}
			throw;
		}

		i32? ExitCode = null;
		try {
			ExitCode = Proc.ExitCode;
		} catch (InvalidOperationException) {
			// 進程尚未結束（例如孫進程仍持有管道）；退出碼留空。
		}

		var Content = BuildContent(Buf, ExitCode, TimedOut, TimeoutMs);

		// 4: 截斷時把完整輸出落檔；沒有截斷就不寫檔。
		if (Buf.Truncated && Spill is not null) {
			str FullText;
			lock (Buf.Gate) {
				FullText = Buf.Full.ToString();
			}
			var R = await Spill.SpillAsync(SessId, FullText, Ct);
			Content += R.Ok
				? SvcSpill.MkNotice(R) + "\n"
				: $"[spill failed: {R.Error}]\n";
		}

		var IsError = TimedOut || (ExitCode is not null && ExitCode != 0);
		return IsError ? ToolOuts.Err(Content) : ToolOuts.Ok(Content);
	}

	[Doc("把一行追加到合併輸出；超過上限就截斷並標記。")]
	static void AppendCapped(OutputBuf Buf, str Line) {
		// 兩個 DataReceived 回調在執行緒池上並行進來；StringBuilder 與 Truncated 都必須在同一把鎖內。
		lock (Buf.Gate) {
			// 完整輸出永遠保留，供截斷時落檔。
			Buf.Full.Append(Line).Append('\n');

			if (Buf.Truncated) {
				return;
			}
			var Cost = Line.Length + 1;
			if (Buf.Sb.Length + Cost > MaxOutputChars) {
				var Remain = MaxOutputChars - Buf.Sb.Length;
				if (Remain > 0) {
					Buf.Sb.Append(Line, 0, (i32)Math.Min(Remain, Line.Length));
				}
				Buf.Truncated = true;
				return;
			}
			Buf.Sb.Append(Line).Append('\n');
		}
	}

	[Doc("組最終正文：輸出、超時說明、截斷說明、退出碼。")]
	static str BuildContent(OutputBuf Buf, i32? ExitCode, bool TimedOut, i64 TimeoutMs) {
		str Text;
		bool Truncated;
		lock (Buf.Gate) {
			Text = Buf.Sb.ToString();
			Truncated = Buf.Truncated;
		}

		var Sb = new StringBuilder(Text);
		if (Sb.Length > 0 && Sb[^1] != '\n') {
			Sb.Append('\n');
		}
		if (TimedOut) {
			Sb.Append($"[timeout: process tree killed after {TimeoutMs} ms]\n");
		}
		if (Truncated) {
			Sb.Append($"[output truncated at {MaxOutputChars} characters]\n");
		}
		Sb.Append($"[exit code: {ExitCode?.ToString() ?? "null"}]\n");
		return Sb.ToString();
	}

	[Doc("殺整棵進程樹；已結束或不支援時靜默略過。")]
	static void KillTree(Process Proc) {
		try {
			if (!Proc.HasExited) {
				Proc.Kill(entireProcessTree: true);
			}
		} catch (Exception ex) when (
			ex is InvalidOperationException
			or NotSupportedException
			or Win32Exception
		) {
			// 進程剛好結束或平臺不支援整樹終止；沒有可做的補救。
		}
	}
}
