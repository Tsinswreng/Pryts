namespace Pryts.Test.Agent.Tools;

using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Tsinswreng.CsTreeTest;

// 實現文件：只放 bash 命令閘門用例的實現，聲明見 TestBashGate.cs。
public partial class TestTools {
	public partial void RegisterBashGate() {
		this.AddTestCase(nameof(Bash_Gate_BlocksGitWrite), Bash_Gate_BlocksGitWrite!);
		this.AddTestCase(nameof(Bash_Gate_AllowsReadOnly), Bash_Gate_AllowsReadOnly!);
		this.AddTestCase(nameof(Bash_Gate_AllowDangerous_Bypasses), Bash_Gate_AllowDangerous_Bypasses!);
		this.AddTestCase(nameof(Bash_Gate_CustomRules), Bash_Gate_CustomRules!);
		this.AddTestCase(nameof(Bash_Gate_TagAndBranchCreation), Bash_Gate_TagAndBranchCreation!);
	}

	public partial async Task<nil> Bash_Gate_BlocksGitWrite(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Cfg = new FakeAgentCfgSrc();
		var Jobs = new SvcJobs();
		try {
			var Out = await ToolTestKit.Run(
				new BashTool(Jobs) { Cfg = Cfg }
				,ToolTestKit.J(("command", "git commit -m test"))
				,Tmp.Path
			);

			T(Out.IsError, "危險的 git 寫操作應被拒絕");
			T(
				Out.Content.Contains("command gate", StringComparison.OrdinalIgnoreCase)
				,"拒絕訊息應說明命令閘門"
			);
			T(Out.Content.Contains("git", StringComparison.OrdinalIgnoreCase), "拒絕訊息應帶命中規則");
			T(Out.Content.Contains("allow_dangerous", StringComparison.OrdinalIgnoreCase), "應提示可硬闖的參數");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Gate_AllowsReadOnly(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Out = await ToolTestKit.Run(
				new BashTool(Jobs) { Cfg = new FakeAgentCfgSrc() }
				,ToolTestKit.J(("command", "echo allowed"))
				,Tmp.Path
			);

			T(!Out.IsError, $"讀取類命令不該被拒：{Out.Content}");
			T(Out.Content.Contains("allowed"), $"應實際執行，實際：{Out.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Gate_AllowDangerous_Bypasses(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Cfg = new FakeAgentCfgSrc();
		Cfg.Cur.CmdGateRulesJson = """[{"pattern":"^echo\\b","note":"測試用規則","level":"block"}]""";
		var Jobs = new SvcJobs();
		try {
			var Out = await ToolTestKit.Run(
				new BashTool(Jobs) { Cfg = Cfg }
				,ToolTestKit.J(("command", "echo bypassed"), ("allow_dangerous", true))
				,Tmp.Path
			);

			T(!Out.IsError, $"硬闖應照跑：{Out.Content}");
			T(Out.Content.Contains("已繞過閘門"), $"應標明已繞過，實際：{Out.Content}");
			T(Out.Content.Contains("bypassed"), $"命令應實際執行，實際：{Out.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Gate_CustomRules(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Cfg = new FakeAgentCfgSrc();
		Cfg.Cur.CmdGateRulesJson = """[{"pattern":"^forbidden$","note":"自訂規則","level":"block"}]""";
		var Jobs = new SvcJobs();
		try {
			var Blocked = await ToolTestKit.Run(
				new BashTool(Jobs) { Cfg = Cfg }
				,ToolTestKit.J(("command", "forbidden"))
				,Tmp.Path
			);
			T(Blocked.IsError, "自訂規則應生效");
			T(Blocked.Content.Contains("自訂規則"), $"應帶自訂原因，實際：{Blocked.Content}");

			var Allowed = await ToolTestKit.Run(
				new BashTool(Jobs) { Cfg = Cfg }
				,ToolTestKit.J(("command", "echo other"))
				,Tmp.Path
			);
			T(!Allowed.IsError || Allowed.Content.Contains("exit code"), "自訂規則不該誤攔其他命令");
			T(!Allowed.Content.Contains("Command blocked"), "其他命令不該被閘門擋");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Bash_Gate_TagAndBranchCreation(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Jobs = new SvcJobs();
		try {
			var Tool = new BashTool(Jobs) { Cfg = new FakeAgentCfgSrc() };
			foreach (var Cmd in new[] { "git tag v1", "git branch feature" }) {
				var Blocked = await ToolTestKit.Run(
					Tool
					,ToolTestKit.J(("command", Cmd))
					,Tmp.Path
				);
				T(Blocked.IsError, $"`{Cmd}` 應被閘門拒絕");
				T(
					Blocked.Content.Contains("command gate", StringComparison.OrdinalIgnoreCase)
					,$"`{Cmd}` 的拒絕訊息應帶 command gate，實際：{Blocked.Content}"
				);
			}

			foreach (var Cmd in new[] { "git tag", "git branch", "git branch -a" }) {
				var Allowed = await ToolTestKit.Run(
					new BashTool(Jobs) { Cfg = new FakeAgentCfgSrc() }
					,ToolTestKit.J(("command", Cmd))
					,Tmp.Path
				);
				T(
					!Allowed.Content.Contains("command gate", StringComparison.OrdinalIgnoreCase)
					,$"`{Cmd}` 不該被閘門擋，實際：{Allowed.Content}"
				);
			}
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}
}
