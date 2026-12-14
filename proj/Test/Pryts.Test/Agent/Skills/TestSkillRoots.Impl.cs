//Impl: 聲明見 TestSkillRoots.cs。
namespace Pryts.Test.Agent.Skills;

using Pryts.Biz.Agent.Prompt;
using Pryts.Biz.Agent.Skills;
using Pryts.Biz.Agent.Tools;
using Pryts.Test.Agent.Engine;
using Pryts.Test.Agent.Tools;
using Tsinswreng.CsTreeTest;

public partial class TestSkillRoots{
	public partial async Task<nil> Roots_FindsUpwards(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		// 工作區根有技能；cwd 是它下面兩層的子專案。
		MkSkill(Tmp.P(".agents/skills/demo"), "demo", "示範技能", "# 正文");
		var Cwd = Tmp.P("proj/app");
		Directory.CreateDirectory(Cwd);

		var Roots = SkillRoots.Resolve(Cwd);

		T(Roots.Count == 1, $"應找到一個根，實際 {Roots.Count}");
		T(
			str.Equals(Path.GetFullPath(Roots[0]), Path.GetFullPath(Tmp.P(".agents/skills")), StringComparison.OrdinalIgnoreCase),
			$"根應是工作區的 .agents/skills，實際 {Roots[0]}"
		);
		return NIL;
	}

	public partial async Task<nil> Roots_StopsAtEightLevels(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/demo"), "demo", "示範技能", "# 正文");

		// 1: 距工作區根 8 層的子目錄 → 找得到。
		var Eight = Tmp.Path;
		for (var i = 1; i <= 8; i++){
			Eight = Path.Combine(Eight, "d" + i);
		}
		Directory.CreateDirectory(Eight);
		T(SkillRoots.Resolve(Eight).Count == 1, "第 8 層應還找得到");

		// 2: 距工作區根 9 層 → 超出上限，找不到。
		var Nine = Path.Combine(Eight, "d9");
		Directory.CreateDirectory(Nine);
		T(SkillRoots.Resolve(Nine).Count == 0, "第 9 層應超出上限而找不到");
		return NIL;
	}

	public partial async Task<nil> Roots_ExplicitWins(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/up"), "up", "上層技能", "# 正文");
		var Custom = Tmp.P("custom/skills");
		MkSkill(Path.Combine(Custom, "explicit"), "explicit", "顯式技能", "# 正文");
		var Cwd = Tmp.P("sub");
		Directory.CreateDirectory(Cwd);

		var Roots = SkillRoots.Resolve(Cwd, [Custom]);

		T(Roots.Count == 1, $"顯式 paths 應只有一個根，實際 {Roots.Count}");
		var Names = SkillCatalog.Scan(Roots).Select(x => x.Name).ToList();
		T(Names.Contains("explicit"), "應含顯式路徑的技能");
		T(!Names.Contains("up"), "不該再混入上層搜尋到的技能");
		return NIL;
	}

	public partial async Task<nil> Roots_EnvOverridesUpwards(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/up"), "up", "上層技能", "# 正文");
		var EnvDir = Tmp.P("env-skills");
		MkSkill(Path.Combine(EnvDir, "fromenv"), "fromenv", "環境變數技能", "# 正文");

		var Old = Environment.GetEnvironmentVariable(SkillRoots.EnvVar);
		try{
			Environment.SetEnvironmentVariable(SkillRoots.EnvVar, EnvDir);

			var Roots = SkillRoots.Resolve(Tmp.P(".agents/skills"));
			var Names = SkillCatalog.Scan(Roots).Select(x => x.Name).ToList();

			T(Names.Contains("fromenv"), "應用到環境變數指定的根");
			T(!Names.Contains("up"), "環境變數優先，不該再走上層搜尋");
		} finally{
			Environment.SetEnvironmentVariable(SkillRoots.EnvVar, Old);
		}
		return NIL;
	}

	public partial async Task<nil> Catalog_TypOnly_IsSkipped(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Root = Tmp.P(".agents/skills");
		MkSkill(Path.Combine(Root, "good"), "good", "正常技能", "# 正文");
		var TypOnly = Path.Combine(Root, "typ-only");
		Directory.CreateDirectory(TypOnly);
		await File.WriteAllTextAsync(Path.Combine(TypOnly, "SKILL.typ"), "= 只有 typ", CT.None);

		var Names = SkillCatalog.Scan([Root]).Select(x => x.Name).ToList();

		T(Names.Contains("good"), "正常技能應被列出");
		T(!Names.Contains("typ-only"), "只有 SKILL.typ 的目錄不該被列出");
		return NIL;
	}

	public partial async Task<nil> SkillTool_ListsFromWorkspaceRoot(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/demo"), "demo", "示範技能", "# 正文");
		var Cwd = Tmp.P("proj/app");
		Directory.CreateDirectory(Cwd);

		var Out = await ToolTestKit.Run(new SkillTool(), "{}", Cwd);

		T(!Out.IsError, $"列出技能不該失敗：{Out.Content}");
		T(Out.Content.Contains("demo"), $"應列出工作區根的技能，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> SkillTool_LoadsFromWorkspaceRoot(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/demo"), "demo", "示範技能", "# 工作區根技能正文");
		var Cwd = Tmp.P("proj/app");
		Directory.CreateDirectory(Cwd);

		var Out = await ToolTestKit.Run(new SkillTool(), ToolTestKit.J(("name", "demo")), Cwd);

		T(!Out.IsError, $"載入技能不該失敗：{Out.Content}");
		T(Out.Content.Contains("工作區根技能正文"), $"應含正文，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> SkillTool_PathsOutsideCwd_Rejected(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Root = Tmp.P(".agents/skills");
		MkSkill(Path.Combine(Root, "demo"), "demo", "示範技能", "# 正文");
		var Cwd = Tmp.P("proj/app");
		Directory.CreateDirectory(Cwd);

		// 模型給的路徑在工作目錄之外; 這是邊界, 必須拒絕。
		var Out = await ToolTestKit.Run(new SkillTool(), ToolTestKit.J(("paths", new[] { Root })), Cwd);

		T(Out.IsError, $"工作目錄外的 paths 應被拒絕，實際：{Out.Content}");
		T(Out.Content.Contains("outside", StringComparison.OrdinalIgnoreCase), $"訊息應說明越界：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> SkillTool_PathsInsideCwd_Allowed(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Custom = Tmp.P("custom-skills");
		MkSkill(Path.Combine(Custom, "gamma"), "gamma", "Gamma desc", "# Gamma body");

		// 自訂根在工作目錄之下, 屬於模型可指定的範圍。
		var Out = await ToolTestKit.Run(new SkillTool(), ToolTestKit.J(("paths", new[] { Custom })), Tmp.Path);

		T(!Out.IsError, $"工作目錄內的 paths 不該失敗：{Out.Content}");
		T(Out.Content.Contains("gamma", StringComparison.Ordinal), $"應列出技能，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Catalog_LargeBody_Truncated(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Dir = Tmp.P(".agents/skills/big");
		MkSkill(Dir, "big", "大檔技能", "# 開頭");
		// 600KB 正文: 超過 512KB 上限。
		await File.AppendAllTextAsync(
			Path.Combine(Dir, "SKILL.md"), new str('長', 600 * 1024), CT.None
		);

		var Index = SkillCatalog.Scan([Tmp.P(".agents/skills")]);
		T(Index.Count == 1, $"索引仍應找到該技能，實際 {Index.Count}");
		T(Index[0].Name == "big", $"名稱應取自 YAML 頭，實際 {Index[0].Name}");

		var Body = SkillCatalog.LoadBody(Index[0]);
		T(
			Body.Length < 512 * 1024 + 200,
			$"正文應截斷在上限附近，實際 {Body.Length}"
		);
		T(Body.Contains("truncated at", StringComparison.Ordinal), "應標明截斷");
		T(Body.Contains("開頭", StringComparison.Ordinal), "開頭內容應保留");
		return NIL;
	}

	public partial async Task<nil> Prompt_SecSkills_FromUpwardRoot(obj? O){
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		MkSkill(Tmp.P(".agents/skills/demo"), "demo", "示範技能說明", "# 正文");
		var Cwd = Tmp.P("proj/app");
		Directory.CreateDirectory(Cwd);

		var Sec = SvcPromptBuilder.SecSkills(Cwd);

		T(Sec.Contains("demo", StringComparison.Ordinal), $"技能清單應列出 demo，實際：{Sec}");
		T(Sec.Contains("示範技能說明", StringComparison.Ordinal), "技能清單應含描述");
		return NIL;
	}

	public partial async Task<nil> PromptBuilder_SkillCache_Ttl(obj? O){
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		MkSkill(Path.Combine(Env.Cwd, ".agents", "skills", "one"), "one", "第一個", "# 正文");

		var First = Env.PromptBuilder.SecSkillsCached(Env.Cwd);
		T(First.Contains("one", StringComparison.Ordinal), "第一次應看到 one");

		// 1: TTL 內新增技能不該反映（快取生效）。
		MkSkill(Path.Combine(Env.Cwd, ".agents", "skills", "two"), "two", "第二個", "# 正文");
		var Second = Env.PromptBuilder.SecSkillsCached(Env.Cwd);
		T(!Second.Contains("two", StringComparison.Ordinal), "TTL 內不該重掃出新技能");

		// 2: 清快取後立刻看到。
		Env.PromptBuilder.ClearCache();
		var Third = Env.PromptBuilder.SecSkillsCached(Env.Cwd);
		T(Third.Contains("two", StringComparison.Ordinal), "清快取後應看到新技能");
		return NIL;
	}

	private static partial void MkSkill(str Dir, str Name, str Description, str Body){
		Directory.CreateDirectory(Dir);
		File.WriteAllText(
			Path.Combine(Dir, "SKILL.md")
			,$"---\nname: {Name}\ndescription: {Description}\n---\n\n{Body}\n"
			,System.Text.Encoding.UTF8
		);
	}
}
