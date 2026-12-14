namespace Pryts.Biz.Agent.Tools;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Pryts.Core;

// 實現文件：只放 SvcJobs 的函數實現，聲明見 SvcJobs.cs。
public partial class SvcJobs {
	public partial str Start(str SessId, str Command, str Cwd, str BashPath, i64 TimeoutMs) {
		var Seq = Interlocked.Increment(ref _NextSeq);
		var Job = new JobState {
			Id = $"job-{Seq}",
			SessId = SessId,
			Command = Command,
			Cwd = Cwd,
			Seq = Seq,
			StartedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
		};

		// 1: 組裝進程。用 ArgumentList 傳 `-c` 與命令，避免自己拼引號時被命令內的引號逃逸。
		var Psi = new ProcessStartInfo {
			FileName = BashPath,
			WorkingDirectory = Cwd,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true,
			// 與前台 BashTool 一致: 子進程輸出一律按 UTF-8 解; 主控台碼頁會讓中文變亂碼。
			StandardOutputEncoding = new UTF8Encoding(false),
			StandardErrorEncoding = new UTF8Encoding(false),
		};
		Psi.ArgumentList.Add("-c");
		Psi.ArgumentList.Add(Command);

		var Proc = new Process {
			StartInfo = Psi,
			EnableRaisingEvents = true,
		};
		Job.Proc = Proc;

		// 2: 先掛事件再啟動，否則極短的命令可能在掛上之前就結束，輸出與退出碼會漏接。
		Proc.OutputDataReceived += (_, E) => {
			if (E.Data is not null) {
				AppendLine(Job, E.Data);
			}
		};
		Proc.ErrorDataReceived += (_, E) => {
			if (E.Data is not null) {
				AppendLine(Job, E.Data);
			}
		};
		Proc.Exited += (_, _) => OnExited(Job);

		// 3: 起不來就讓例外傳回工具層，那裡會轉成清楚的錯誤；不要留一個假的任務。
		Proc.Start();
		Proc.BeginOutputReadLine();
		Proc.BeginErrorReadLine();

		lock (_Gate) {
			_Jobs[Job.Id] = Job;
		}

		// 4: 超時由獨立任務盯；`<= 0` 表示不設超時。
		if (TimeoutMs > 0) {
			_ = TimeoutAsync(Job, TimeoutMs);
		}

		return Job.Id;
	}

	public partial IList<JobInfo> List(str SessId) {
		List<JobState> Snapshot;
		lock (_Gate) {
			Snapshot = _Jobs.Values
				.Where(J => J.SessId == SessId)
				.OrderBy(J => J.Seq)
				.ToList();
		}

		var R = new List<JobInfo>(Snapshot.Count);
		foreach (var J in Snapshot) {
			lock (J.Gate) {
				R.Add(new JobInfo {
					Id = J.Id,
					SessId = J.SessId,
					Command = J.Command,
					Cwd = J.Cwd,
					StartedAtMs = J.StartedAtMs,
					EndedAtMs = J.EndedAtMs,
					Running = J.Running,
					ExitCode = J.ExitCode,
					TimedOut = J.TimedOut,
					OutputChars = J.Output.Length,
					OutputTruncated = J.OutputTruncated,
				});
			}
		}
		return R;
	}

	public partial async Task<JobRead> Read(str SessId, str JobId, i64 Since, bool Wait, i64 WaitTimeoutMs, CT Ct) {
		var Job = Find(SessId, JobId);
		if (Job is null) {
			return new JobRead { Found = false };
		}

		// 1: 可選等待。等待逾時或取消都只回當前快照，不把例外丟給工具層。
		//    用 `WaitAsync` 而不是 `Task.WhenAny(Task.Delay)`：逾時後不會留下一個沒人等的延遲任務。
		if (Wait) {
			try {
				if (WaitTimeoutMs > 0) {
					await Job.Completion.Task.WaitAsync(
						TimeSpan.FromMilliseconds(WaitTimeoutMs)
						,Ct
					);
				} else {
					await Job.Completion.Task.WaitAsync(Ct);
				}
			} catch (TimeoutException) {
				// 等待逾時：任務仍在跑，回當前快照。
			} catch (OperationCanceledException) {
				// 取消不是錯誤：回目前已累積的輸出，由呼叫方決定下一步。
			}
		}

		// 2: 在任務鎖內取快照，保證 Content 與 NextOffset 對應同一份輸出。
		lock (Job.Gate) {
			var Total = Job.Output.Length;
			var Start = (i32)Math.Clamp(Since, 0L, (i64)Total);
			return new JobRead {
				Found = true,
				Content = Job.Output.ToString(Start, Total - Start),
				NextOffset = Total,
				Running = Job.Running,
				ExitCode = Job.ExitCode,
				TimedOut = Job.TimedOut,
				OutputTruncated = Job.OutputTruncated,
			};
		}
	}

	public partial JobKillResult Kill(str SessId, str JobId) {
		var Job = Find(SessId, JobId);
		if (Job is null) {
			return new JobKillResult {
				Found = false,
				Message = $"Job `{JobId}` was not found in this session.",
			};
		}

		// 1: 先看是否還在跑。已結束的任務沒有可殺的東西，但這不是錯誤。
		bool Running;
		i32? ExitCode;
		lock (Job.Gate) {
			Running = Job.Running;
			ExitCode = Job.ExitCode;
		}
		if (!Running) {
			return new JobKillResult {
				Found = true,
				Killed = false,
				Message = $"Job `{Job.Id}` already finished (exit code {ExitCode?.ToString() ?? "null"}); nothing to kill.",
			};
		}

		// 2: 殺整個進程樹；子進程（例如 `sleep` 被 `bash` 包一層）若只殺父會殘留。
		var Killed = KillProcess(Job);
		return new JobKillResult {
			Found = true,
			Killed = Killed,
			Message = Killed
				? $"Killed job `{Job.Id}` and its process tree."
				: $"Job `{Job.Id}` was already finishing; nothing to kill.",
		};
	}

	public partial i32 KillSess(str SessId) {
		List<JobState> Snapshot;
		lock (_Gate) {
			Snapshot = _Jobs.Values.Where(J => J.SessId == SessId).ToList();
		}

		i32 Count = 0;
		foreach (var Job in Snapshot) {
			bool Running;
			lock (Job.Gate) {
				Running = Job.Running;
			}
			if (Running && KillProcess(Job)) {
				Count++;
			}
		}
		return Count;
	}

	public partial void Dispose() {
		List<JobState> Snapshot;
		lock (_Gate) {
			Snapshot = _Jobs.Values.ToList();
			_Jobs.Clear();
		}

		foreach (var Job in Snapshot) {
			KillProcess(Job);
			Job.Proc?.Dispose();
		}
	}

	[Doc("按會話與 id 找任務；不屬於該會話時回 null，做到會話隔離。")]
	JobState? Find(str SessId, str JobId) {
		lock (_Gate) {
			if (!_Jobs.TryGetValue(JobId, out var Job)) {
				return null;
			}
			return Job.SessId == SessId ? Job : null;
		}
	}

	[Doc("進程結束時回收退出碼與時刻，並喚醒等待者。")]
	void OnExited(JobState Job) {
		i32? Code = null;
		try {
			Code = Job.Proc?.ExitCode;
		} catch (InvalidOperationException) {
			// 進程從未成功啟動或已被釋放；保持 null。
		}

		lock (Job.Gate) {
			Job.ExitCode = Code;
			Job.EndedAtMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
			Job.Running = false;
		}
		Job.Completion.TrySetResult();

		// 完成的任務不能永不出字典：先按數量丟掉最舊的，再排一次定時清理。
		TrimFinished(Job.SessId);
		_ = CleanupLater(Job);
	}

	[Doc("按數量上限丟棄最舊的已結束任務，並釋放進程句柄。")]
	void TrimFinished(str SessId) {
		List<JobState> ToDispose = [];
		lock (_Gate) {
			var Finished = _Jobs.Values
				.Where(J => J.SessId == SessId && !J.Running)
				.OrderBy(J => J.Seq)
				.ToList();
			while (Finished.Count > MaxFinishedJobsPerSess) {
				var Old = Finished[0];
				Finished.RemoveAt(0);
				if (_Jobs.Remove(Old.Id)) {
					ToDispose.Add(Old);
				}
			}
		}

		foreach (var Old in ToDispose) {
			Old.Proc?.Dispose();
		}
	}

	[Doc("定時清理：任務結束一段時間後從管理器移除並釋放句柄。")]
	async Task CleanupLater(JobState Job) {
		try {
			await Task.Delay(FinishedRetention);
		} catch (Exception ex) when (ex is ArgumentException or OverflowException) {
			AppLog.Warn($"Job `{Job.Id}` cleanup was skipped: {ex.Message}");
			return;
		}

		JobState? Removed = null;
		lock (_Gate) {
			if (_Jobs.TryGetValue(Job.Id, out var Cur) && ReferenceEquals(Cur, Job)) {
				_Jobs.Remove(Job.Id);
				Removed = Job;
			}
		}
		Removed?.Proc?.Dispose();
	}

	[Doc("超時監控：到點仍在跑就標記並殺整棵進程樹。")]
	static async Task TimeoutAsync(JobState Job, i64 TimeoutMs) {
		try {
			await Task.Delay(TimeSpan.FromMilliseconds(TimeoutMs));
		} catch (Exception ex) when (ex is ArgumentException or OverflowException) {
			// 只有時間值超界是預期外的輸入錯誤；其餘例外不該被吞掉。
			AppLog.Warn($"Job `{Job.Id}` timeout monitor was skipped: {ex.Message}");
			return;
		}

		bool Running;
		lock (Job.Gate) {
			Running = Job.Running;
			if (Running) {
				Job.TimedOut = true;
			}
		}
		if (Running) {
			KillProcess(Job);
		}
	}

	[Doc("""
	把一行追加到輸出；超過上限就只留前面部分並標記截斷。

	*為何要留 Full*: 截斷之後模型只能看到前一百萬字符, 其餘要靠 spill 檔補讀;
	Full 是落檔的來源, 故即使顯示被截斷也要繼續累積。
	*為何落檔在背景做*: 這個回調由進程的輸出執行緒直接呼叫, 在這裡等檔案 IO
	會把管道堵住, 反而讓子進程寫不進來。
	""")]
	void AppendLine(JobState Job, str Line) {
		str? ToSpill = null;
		lock (Job.Gate) {
			// 1: 完整內容一律累積, 它是 spill 的來源。
			Job.Full.Append(Line).Append('\n');
			if (Job.OutputTruncated) {
				return;
			}
			var Cost = Line.Length + 1;
			if (Job.Output.Length + Cost > MaxOutputChars) {
				var Remain = MaxOutputChars - Job.Output.Length;
				if (Remain > 0) {
					Job.Output.Append(Line, 0, (i32)Math.Min(Remain, Line.Length));
				}
				Job.OutputTruncated = true;
				// 2: 第一次截斷時把全文交給 spill; 同一任務只做一次。
				if (Spill is not null && Job.SpillPath.Length == 0) {
					Job.SpillPath = "(spilling)";
					ToSpill = Job.Full.ToString();
				}
			} else {
				Job.Output.Append(Line).Append('\n');
			}
		}
		if (ToSpill is not null) {
			var SessId = Job.SessId;
			var JobId = Job.Id;
			_ = Task.Run(async () => {
				try {
					var Res = await Spill!.SpillAsync(SessId, ToSpill, default).ConfigureAwait(false);
					Job.SpillPath = Res.Path;
					AppLog.Info($"Background job {JobId} output spilled to {Res.Path}.");
				} catch (Exception ex) {
					Job.SpillPath = "";
					AppLog.Warn($"Failed to spill background job {JobId} output: {ex.Message}");
				}
			});
		}
	}

	[Doc("殺整個進程樹；進程已結束或和平臺不支援時回 false。")]
	static bool KillProcess(JobState Job) {
		try {
			var Proc = Job.Proc;
			if (Proc is null || Proc.HasExited) {
				return false;
			}
			Proc.Kill(entireProcessTree: true);
			return true;
		} catch (Exception ex) when (
			ex is InvalidOperationException
			or NotSupportedException
			or Win32Exception
		) {
			return false;
		}
	}
}
