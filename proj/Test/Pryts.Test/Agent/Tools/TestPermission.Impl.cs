namespace Pryts.Test.Agent.Tools;

using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

// 實現文件：只放權限與註冊表用例的實現，聲明見 TestPermission.cs。
public partial class TestTools {
	public partial void RegisterPermission() {
		this.AddTestCase(nameof(ReadOnly_ReadFile_Allowed), ReadOnly_ReadFile_Allowed!);
		this.AddTestCase(nameof(ReadOnly_GlobAndGrep_Allowed), ReadOnly_GlobAndGrep_Allowed!);
		this.AddTestCase(nameof(ReadOnly_Mutations_RejectedWithMode), ReadOnly_Mutations_RejectedWithMode!);
		this.AddTestCase(nameof(Full_Edit_Allowed), Full_Edit_Allowed!);
		this.AddTestCase(nameof(Registry_FindsAllTools), Registry_FindsAllTools!);
		this.AddTestCase(nameof(Registry_DuplicateName_Throws), Registry_DuplicateName_Throws!);
	}

	public partial async Task<nil> ReadOnly_ReadFile_Allowed(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "hello\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new ReadFileTool()
			,ToolTestKit.J(("path", File))
			,Tmp.Path
			,EPermMode.ReadOnly
		);

		T(!Out.IsError, $"只讀模式讀檔應放行：{Out.Content}");
		T(Out.Content.Contains("hello"), $"應回檔案內容，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> ReadOnly_GlobAndGrep_Allowed(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		await System.IO.File.WriteAllTextAsync(Tmp.P("a.cs"), "needle\n", CancellationToken.None);

		var Glob = await ToolTestKit.Run(
			new GlobTool()
			,ToolTestKit.J(("pattern", "*.cs"))
			,Tmp.Path
			,EPermMode.ReadOnly
		);
		T(!Glob.IsError, $"只讀模式找檔應放行：{Glob.Content}");
		T(Glob.Content.Contains("a.cs"), $"應找到 a.cs，實際：{Glob.Content}");

		var Grep = await ToolTestKit.Run(
			new GrepTool()
			,ToolTestKit.J(("pattern", "needle"))
			,Tmp.Path
			,EPermMode.ReadOnly
		);
		T(!Grep.IsError, $"只讀模式搜內容應放行：{Grep.Content}");
		T(Grep.Content.Contains("a.cs:1:needle"), $"應命中，實際：{Grep.Content}");
		return NIL;
	}

	public partial async Task<nil> ReadOnly_Mutations_RejectedWithMode(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "old\n", CancellationToken.None);
		var Jobs = new SvcJobs();
		try {
			var Write = await ToolTestKit.Run(
				new WriteFileTool()
				,ToolTestKit.J(("path", Tmp.P("new.txt")), ("content", "x"))
				,Tmp.Path
				,EPermMode.ReadOnly
			);
			T(Write.IsError, "只讀模式寫檔應被拒絕");
			T(Write.Content.Contains("ReadOnly"), $"應說明模式，實際：{Write.Content}");

			var Edit = await ToolTestKit.Run(
				new EditFileTool()
				,ToolTestKit.J(("path", File), ("old", "old"), ("new", "new"))
				,Tmp.Path
				,EPermMode.ReadOnly
			);
			T(Edit.IsError, "只讀模式改檔應被拒絕");
			T(Edit.Content.Contains("ReadOnly"), $"應說明模式，實際：{Edit.Content}");
			T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "old\n", "被拒絕時檔案不得改動");

			var Bash = await ToolTestKit.Run(
				new BashTool(Jobs)
				,ToolTestKit.J(("description", "Run a test command"), ("command", "echo x"))
				,Tmp.Path
				,EPermMode.ReadOnly
			);
			T(Bash.IsError, "只讀模式 bash 應被拒絕");
			T(Bash.Content.Contains("ReadOnly"), $"應說明模式，實際：{Bash.Content}");
		} finally {
			Jobs.Dispose();
		}
		return NIL;
	}

	public partial async Task<nil> Full_Edit_Allowed(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "old\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "old"), ("new", "new"))
			,Tmp.Path
			,EPermMode.Full
		);

		T(!Out.IsError, $"完全權限改檔應放行：{Out.Content}");
		T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "new\n", "應完成替換");
		return NIL;
	}

	public partial Task<nil> Registry_FindsAllTools(obj? O) {
		var T = Assert.IsTrue;
		var Jobs = new SvcJobs();
		var Store = new FakeSessionStore();
		var Agent = new FakeAgentSvc(Store);
		var UserAsk = new FakeUserAsk();
		try {
			var Registry = new SvcToolRegistry([
				new ReadFileTool(),
				new WriteFileTool(),
				new EditFileTool(),
				new GlobTool(),
				new GrepTool(),
				new BashTool(Jobs),
				new JobListTool(Jobs),
				new JobOutputTool(Jobs),
				new JobKillTool(Jobs),
				new SkillTool(),
				new TodoWriteTool(Store),
				new AskUserTool(UserAsk),
				new SubagentTool(Store, Agent),
				new ListAgentsTool(Store),
				new InterruptAgentTool(Agent, Store),
			]);

			T(Registry.All.Count == 15, $"應註冊 15 個工具，實際 {Registry.All.Count}");
			T(Registry.Find(ToolNames.Read) is ReadFileTool, "read 應解析成 ReadFileTool");
			T(Registry.Find(ToolNames.Write) is WriteFileTool, "write 應解析成 WriteFileTool");
			T(Registry.Find(ToolNames.Edit) is EditFileTool, "edit 應解析成 EditFileTool");
			T(Registry.Find(ToolNames.Glob) is GlobTool, "glob 應解析成 GlobTool");
			T(Registry.Find(ToolNames.Grep) is GrepTool, "grep 應解析成 GrepTool");
			T(Registry.Find(ToolNames.Bash) is BashTool, "bash 應解析成 BashTool");
			T(Registry.Find(ToolNames.JobList) is JobListTool, "job_list 應解析成 JobListTool");
			T(Registry.Find(ToolNames.JobOutput) is JobOutputTool, "job_output 應解析成 JobOutputTool");
			T(Registry.Find(ToolNames.JobKill) is JobKillTool, "job_kill 應解析成 JobKillTool");
			T(Registry.Find(ToolNames.Skill) is SkillTool, "skill 應解析成 SkillTool");
			T(Registry.Find(ToolNames.TodoWrite) is TodoWriteTool, "todo_write 應解析成 TodoWriteTool");
			T(Registry.Find(ToolNames.AskUser) is AskUserTool, "ask_user 應解析成 AskUserTool");
			T(Registry.Find(ToolNames.Subagent) is SubagentTool, "subagent 應解析成 SubagentTool");
			T(Registry.Find(ToolNames.ListAgents) is ListAgentsTool, "list_agents 應解析成 ListAgentsTool");
			T(Registry.Find(ToolNames.InterruptAgent) is InterruptAgentTool, "interrupt_agent 應解析成 InterruptAgentTool");
			T(Registry.Find("no-such-tool") is null, "未知工具應回 null");
			AssertDefsValid(Registry.All);
		} finally {
			Jobs.Dispose();
		}
		return Task.FromResult<nil>(NIL);
	}

	public partial Task<nil> Registry_DuplicateName_Throws(obj? O) {
		var T = Assert.IsTrue;
		var Threw = false;
		try {
			_ = new SvcToolRegistry([new ReadFileTool(), new ReadFileTool()]);
		} catch (ArgumentException) {
			Threw = true;
		}
		T(Threw, "重名工具應在構造時拋 ArgumentException");
		return Task.FromResult<nil>(NIL);
	}

	[Doc("每個工具的 Name／Description／ParamsSchemaJson 都要齊全，且 schema 必須是合法 JSON 物件。")]
	static void AssertDefsValid(IList<ITool> Tools) {
		foreach (var Tool in Tools) {
			var Def = Tool.Def;
			Assert.IsTrue(Def.Name.Length > 0, "工具名不得為空");
			Assert.IsTrue(Def.Description.Length > 0, $"{Def.Name} 缺少說明");
			using var Doc = System.Text.Json.JsonDocument.Parse(Def.ParamsSchemaJson);
			Assert.IsTrue(
				Doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
				,$"{Def.Name} 的參數 schema 必須是 JSON 物件"
			);
			Assert.IsTrue(
				Doc.RootElement.TryGetProperty("properties", out _)
				,$"{Def.Name} 的參數 schema 缺少 properties"
			);
		}
	}
}
