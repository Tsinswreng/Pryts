namespace Pryts.Test.Agent.Tools;

using System.Diagnostics;
using System.Text;
using Pryts.Biz.Agent;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Tsinswreng.CsTreeTest;

// 實現文件：只放 bash 與背景任務用例的實現，聲明見 TestBashJobs.cs。
public partial class TestTools {
	public partial void RegisterBashJobs() {
		this.AddTestCase(nameof(Bash_ExitCodeAndMergedOutput), Bash_ExitCodeAndMergedOutput!);
		this.AddTestCase(nameof(Bash_ReadOnly_Rejected), Bash_ReadOnly_Rejected!);
		this.AddTestCase(nameof(Bash_Timeout_KillsTree), Bash_Timeout_KillsTree!);
		this.AddTestCase(nameof(Bash_Background_ReadAndKill), Bash_Background_ReadAndKill!);
		this.AddTestCase(nameof(Bash_Background_Timeout), Bash_Background_Timeout!);
		this.AddTestCase(nameof(Bash_JobSessionIsolation), Bash_JobSessionIsolation!);
		this.AddTestCase(nameof(BashLocator_NotFound_ExplainsFix), BashLocator_NotFound_ExplainsFix!);
		this.AddTestCase(nameof(Bash_Background_Truncated_Spills), Bash_Background_Truncated_Spills!);
		this.AddTestCase(nameof(BashOutput_LongLine_Truncated), BashOutput_LongLine_Truncated!);
	}

	public partial async Task<nil> Bash_ExitCodeAndMergedOutput(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Out = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "echo out; echo err >&2; exit 3"))
				,Tmp.Path
			);

			T(Out.IsError, "非零退出碼應為失敗");
			T(Out.Content.Contains("out"), $"應含 stdout，實際：{Out.Content}");
			T(Out.Content.Contains("err"), $"應含 stderr，實際：{Out.Content}");
			T(Out.Content.Contains("[exit code: 3]"), $"應回報退出碼，實際：{Out.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_ReadOnly_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Out = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "echo should-not-run"))
				,Tmp.Path
				,EPermMode.ReadOnly
			);

			T(Out.IsError, "只讀模式執行命令應被拒絕");
			T(Out.Content.Contains("ReadOnly"), $"應說明當前模式，實際：{Out.Content}");
			T(!Out.Content.Contains("should-not-run"), "被拒絕的命令不該執行");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Timeout_KillsTree(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Watch = Stopwatch.StartNew();
			var Out = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "sleep 5"), ("timeout_ms", 300))
				,Tmp.Path
			);
			Watch.Stop();

			T(Out.IsError, "超時應為失敗");
			T(Out.Content.Contains("[timeout:"), $"應說明超時，實際：{Out.Content}");
			T(Watch.ElapsedMilliseconds < 4000, $"應在超時後立刻返回，實際 {Watch.ElapsedMilliseconds}ms");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Background_ReadAndKill(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			// 1: 起一個會自己結束的背景任務，等它跑完再讀。
			var Started = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "echo start; sleep 0.4; echo done"), ("run_in_background", true))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			T(!Started.IsError, $"起背景任務不該失敗：{Started.Content}");
			var JobId = ExtractJobId(Started.Content);
			T(JobId.StartsWith("job-"), $"應回任務 id，實際：{Started.Content}");

			var Read = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", JobId), ("wait", true), ("timeout_ms", 10000))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			T(!Read.IsError, $"讀輸出不该失敗：{Read.Content}");
			T(Read.Content.Contains("start"), $"應含先前的輸出，實際：{Read.Content}");
			T(Read.Content.Contains("done"), $"應含等待後的新輸出，實際：{Read.Content}");
			T(Read.Content.Contains("exited"), $"狀態應為已結束，實際：{Read.Content}");
			T(Read.Content.Contains("exit=0"), $"應回退出碼 0，實際：{Read.Content}");

			// 2: 增量讀：讀到 next 之後再讀應為空。
			var Next = ExtractNextOffset(Read.Content);
			var Incremental = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", JobId), ("since", Next))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			T(!Incremental.Content.Contains("start"), $"since 之後不該重讀舊輸出，實際：{Incremental.Content}");

			// 3: 清單要列出它。
			var List = await ToolTestKit.Run(new JobListTool(Jobs), "{}", Tmp.Path, SessId: "sess-bg");
			T(!List.IsError, $"列清單不該失敗：{List.Content}");
			T(List.Content.Contains(JobId), $"清單應含 {JobId}，實際：{List.Content}");
			T(List.Content.Contains("command="), $"清單應含命令，實際：{List.Content}");

			// 4: 終止已結束的任務不是錯誤。
			var Kill = await ToolTestKit.Run(
				new JobKillTool(Jobs)
				,ToolTestKit.J(("job_id", JobId))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			T(!Kill.IsError, $"終止已結束任務不該失敗：{Kill.Content}");
			T(Kill.Content.Contains("already finished"), $"應說明已結束，實際：{Kill.Content}");

			// 5: 再起一個長任務，這次真的終止它。
			var Long = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "sleep 10"), ("run_in_background", true))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			var LongId = ExtractJobId(Long.Content);
			var KillRunning = await ToolTestKit.Run(
				new JobKillTool(Jobs)
				,ToolTestKit.J(("job_id", LongId), ("reason", "test cleanup"))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			T(!KillRunning.IsError, $"終止執行中的任務不該失敗：{KillRunning.Content}");
			T(KillRunning.Content.Contains("Killed"), $"應說明已終止，實際：{KillRunning.Content}");

			var AfterKill = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", LongId), ("wait", true), ("timeout_ms", 5000))
				,Tmp.Path
				,SessId: "sess-bg"
			);
			T(!AfterKill.Content.Contains(" running "), $"終止後不該仍在跑，實際：{AfterKill.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Background_Timeout(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Started = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "sleep 5"), ("run_in_background", true), ("timeout_ms", 200))
				,Tmp.Path
				,SessId: "sess-timeout"
			);
			var JobId = ExtractJobId(Started.Content);

			// 給超時任務一點時間觸發；超時是 200ms，1.5s 足夠。
			await Task.Delay(1500);

			var Read = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", JobId))
				,Tmp.Path
				,SessId: "sess-timeout"
			);
			T(!Read.IsError, $"讀輸出不該失敗：{Read.Content}");
			T(Read.Content.Contains("timed-out"), $"應標記超時，實際：{Read.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_JobSessionIsolation(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Started = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "sleep 10"), ("run_in_background", true))
				,Tmp.Path
				,SessId: "sess-a"
			);
			var JobId = ExtractJobId(Started.Content);

			// 1: 別的會話看不到、讀不到、也殺不到它。
			var List = await ToolTestKit.Run(new JobListTool(Jobs), "{}", Tmp.Path, SessId: "sess-b");
			T(List.Content.Contains("No background jobs"), $"別的會話不該看到任務，實際：{List.Content}");

			var Read = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", JobId))
				,Tmp.Path
				,SessId: "sess-b"
			);
			T(Read.IsError, "別的會話讀輸出應為錯誤");

			var Kill = await ToolTestKit.Run(
				new JobKillTool(Jobs)
				,ToolTestKit.J(("job_id", JobId))
				,Tmp.Path
				,SessId: "sess-b"
			);
			T(Kill.IsError, "別的會話終止任務應為錯誤");

			// 2: 會話整體清理要真的殺掉它。
			var Killed = Jobs.KillSess("sess-a");
			T(Killed == 1, $"KillSess 應終止 1 個任務，實際 {Killed}");

			var After = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", JobId), ("wait", true), ("timeout_ms", 5000))
				,Tmp.Path
				,SessId: "sess-a"
			);
			T(!After.Content.Contains(" running "), $"清理後不該仍在跑，實際：{After.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial Task<nil> BashLocator_NotFound_ExplainsFix(obj? O) {
		var T = Assert.IsTrue;

		// 非 Windows 直接從 PATH 解析 `bash`，本用例只驗 Windows 的明確錯誤。
		if (!OperatingSystem.IsWindows()) {
			return Task.FromResult<nil>(NIL);
		}

		var Saved = Environment.GetEnvironmentVariable("PATH");
		try {
			Environment.SetEnvironmentVariable("PATH", "");
			var Found = BashLocator.TryFind(out _, out var Err);
			T(!Found, "PATH 為空時不該找到 bash");
			T(Err is not null && Err.Contains("bash.exe"), $"錯誤應提到 bash.exe，實際：{Err}");
			T(Err is not null && Err.Contains("PATH"), $"錯誤應說明 PATH，實際：{Err}");
		} finally {
			Environment.SetEnvironmentVariable("PATH", Saved);
		}
		return Task.FromResult<nil>(NIL);
	}

	[Doc("從「Started background job `job-1`」這種文案裡取出任務 id。")]

	public partial async Task<nil> Bash_Background_Truncated_Spills(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Spill = new SvcSpill(new FakeBaseDir { Path = Tmp.Path });
		var Jobs = new SvcJobs { Spill = Spill };
		try {
			var Started = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "yes x | head -c 2000200"), ("run_in_background", true))
				,Tmp.Path
				,SessId: "sess-spill"
			);
			T(!Started.IsError, $"起背景任務不該失敗：{Started.Content}");
			var JobId = ExtractJobId(Started.Content);

			var Read = await ToolTestKit.Run(
				new JobOutputTool(Jobs)
				,ToolTestKit.J(("job_id", JobId), ("wait", true), ("timeout_ms", 20000))
				,Tmp.Path
				,SessId: "sess-spill"
			);
			T(!Read.IsError, $"讀輸出不该失敗：{Read.Content}");
			T(Read.Content.Contains("已截斷"), $"應有截斷提示，實際：{Read.Content[^300..]}");
			var Path = ToolTestKit.ExtractSpillPath(Read.Content);
			T(System.IO.File.Exists(Path), $"spill 檔應存在，實際：{Path}");
			T(new System.IO.FileInfo(Path).Length > 1_000_000, "spill 應保留超過顯示上限的完整內容");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> BashOutput_LongLine_Truncated(obj? O) {
		var T = Assert.IsTrue;
		var Text = new string('a', BashOutput.MaxLineBytes + 100) + "\n";
		using var Ms = new MemoryStream(Encoding.UTF8.GetBytes(Text));
		var Lines = new List<str>();
		await BashOutput.PumpAsync(Ms, Lines.Add, CancellationToken.None);

		T(Lines.Count == 1, $"應只產生一行，實際 {Lines.Count}");
		T(Lines[0].Contains("line truncated", StringComparison.OrdinalIgnoreCase), "應標記超長行截斷");
		T(Lines[0].Length <= BashOutput.MaxLineBytes + 80, $"截斷後不應保留整行，實際 {Lines[0].Length}");
		return NIL;
	}

	static str ExtractJobId(str Content) {
		var Start = Content.IndexOf('`');
		if (Start < 0) {
			return "";
		}
		var End = Content.IndexOf('`', Start + 1);
		if (End < 0) {
			return "";
		}
		return Content[(Start + 1)..End];
	}

	[Doc("從 job_output 的首行 `[... next=N]` 取出 next 偏移。")]
	static i64 ExtractNextOffset(str Content) {
		var Key = "next=";
		var Start = Content.IndexOf(Key, StringComparison.Ordinal);
		if (Start < 0) {
			return 0;
		}
		Start += Key.Length;
		var End = Start;
		while (End < Content.Length && char.IsDigit(Content[End])) {
			End++;
		}
		return i64.TryParse(Content.AsSpan(Start, End - Start), out var V) ? V : 0;
	}
}
