namespace Pryts.Test.Agent.Tools;

using Pryts.Biz.Agent.Tools;
using Tsinswreng.CsTreeTest;

// 實現文件：只放技能工具用例的實現，聲明見 TestSkill.cs。
public partial class TestTools {
	public partial void RegisterSkill() {
		this.AddTestCase(nameof(Skill_ListsAvailable), Skill_ListsAvailable!);
		this.AddTestCase(nameof(Skill_LoadsBodyAndFiles), Skill_LoadsBodyAndFiles!);
		this.AddTestCase(nameof(Skill_Unknown_ListsAvailable), Skill_Unknown_ListsAvailable!);
		this.AddTestCase(nameof(Skill_PathsOverride), Skill_PathsOverride!);
	}

	public partial async Task<nil> Skill_ListsAvailable(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/alpha"), "alpha", "Alpha description", "# Alpha body");
		MkSkill(Tmp.P(".agents/skills/beta"), "beta", "Beta description", "# Beta body");

		var Out = await ToolTestKit.Run(new SkillTool(), "{}", Tmp.Path);

		T(!Out.IsError, $"列出技能不該失敗：{Out.Content}");
		T(Out.Content.Contains("alpha"), $"應列出 alpha，實際：{Out.Content}");
		T(Out.Content.Contains("Alpha description"), $"應列出說明，實際：{Out.Content}");
		T(Out.Content.Contains("beta"), $"應列出 beta，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Skill_LoadsBodyAndFiles(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Dir = Tmp.P(".agents/skills/alpha");
		MkSkill(Dir, "alpha", "Alpha description", "# Alpha body");
		await System.IO.File.WriteAllTextAsync(
			System.IO.Path.Combine(Dir, "reference.md"), "ref", CancellationToken.None
		);

		var Out = await ToolTestKit.Run(
			new SkillTool()
			,ToolTestKit.J(("name", "alpha"))
			,Tmp.Path
		);

		T(!Out.IsError, $"載入技能不該失敗：{Out.Content}");
		T(Out.Content.Contains("Alpha body"), $"應含正文，實際：{Out.Content}");
		T(Out.Content.Contains("reference.md"), $"應列出同目錄檔案，實際：{Out.Content}");
		T(!Out.Content.Contains("name: alpha"), "不該把 YAML 頭原樣帶出");
		return NIL;
	}

	public partial async Task<nil> Skill_Unknown_ListsAvailable(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/alpha"), "alpha", "Alpha description", "# Alpha body");

		var Out = await ToolTestKit.Run(
			new SkillTool()
			,ToolTestKit.J(("name", "nope"))
			,Tmp.Path
		);

		T(Out.IsError, "找不到技能應為錯誤");
		T(Out.Content.Contains("not found"), $"應說明找不到，實際：{Out.Content}");
		T(Out.Content.Contains("alpha"), $"應列出可用名稱，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Skill_PathsOverride(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Custom = Tmp.P("custom-skills");
		MkSkill(System.IO.Path.Combine(Custom, "gamma"), "gamma", "Gamma desc", "# Gamma body");

		var Out = await ToolTestKit.Run(
			new SkillTool()
			,ToolTestKit.J(("paths", new[] { Custom }))
			,Tmp.Path
		);

		T(!Out.IsError, $"指定 paths 不該失敗：{Out.Content}");
		T(Out.Content.Contains("gamma"), $"應找到自訂目錄的技能，實際：{Out.Content}");
		return NIL;
	}

	[Doc("在指定目錄造一份帶 YAML 頭的 SKILL.md。")]
	static void MkSkill(str Dir, str Name, str Description, str Body) {
		Directory.CreateDirectory(Dir);
		System.IO.File.WriteAllText(
			System.IO.Path.Combine(Dir, "SKILL.md")
			,$"---\nname: {Name}\ndescription: {Description}\n---\n\n{Body}\n"
			,System.Text.Encoding.UTF8
		);
	}
}
