namespace Pryts.Test.Agent.Skills;

using Tsinswreng.CsTreeTest;

[Doc("""
技能根目錄與技能發現的用例。

*為何獨立成一個測試類*: 這批用例大量操作真實目錄與環境變數，
與其他工具的用例混在一起會讓「誰改了 cwd／env」難以追查。
*整棵子樹不並行*: 環境變數是行程層級的，並行會讓 `Roots_EnvOverrides` 干擾其他用例。
""")]
public partial class TestSkillRoots : Tester{
	public override void Init(){
		// 環境變數用例是行程層級的；整棵子樹不並行，避免與其他技能用例互相干擾。
		this.TestNode.NonParallelizable = true;
		this.AddTestCase(nameof(Roots_FindsUpwards), Roots_FindsUpwards!);
		this.AddTestCase(nameof(Roots_StopsAtEightLevels), Roots_StopsAtEightLevels!);
		this.AddTestCase(nameof(Roots_ExplicitWins), Roots_ExplicitWins!);
		this.AddTestCase(nameof(Roots_EnvOverridesUpwards), Roots_EnvOverridesUpwards!);
		this.AddTestCase(nameof(Catalog_TypOnly_IsSkipped), Catalog_TypOnly_IsSkipped!);
		this.AddTestCase(nameof(SkillTool_ListsFromWorkspaceRoot), SkillTool_ListsFromWorkspaceRoot!);
		this.AddTestCase(nameof(SkillTool_LoadsFromWorkspaceRoot), SkillTool_LoadsFromWorkspaceRoot!);
		this.AddTestCase(nameof(SkillTool_PathsOutsideCwd_Allowed), SkillTool_PathsOutsideCwd_Allowed!);
		this.AddTestCase(nameof(Prompt_SecSkills_FromUpwardRoot), Prompt_SecSkills_FromUpwardRoot!);
		this.AddTestCase(nameof(PromptBuilder_SkillCache_Ttl), PromptBuilder_SkillCache_Ttl!);
	}

	[Doc("cwd 在子目錄時，要往上找到工作區根的 `.agents/skills`。")]
	public partial Task<nil> Roots_FindsUpwards(obj? O);

	[Doc("往上最多找 8 層：第 8 層找得到、第 9 層找不到。")]
	public partial Task<nil> Roots_StopsAtEightLevels(obj? O);

	[Doc("顯式 paths 優先於上層搜尋。")]
	public partial Task<nil> Roots_ExplicitWins(obj? O);

	[Doc("環境變數 `PRYTS_SKILL_DIRS` 優先於上層搜尋。")]
	public partial Task<nil> Roots_EnvOverridesUpwards(obj? O);

	[Doc("只有 SKILL.typ 而沒有 SKILL.md 的技能目錄要被跳過（並記警告）。")]
	public partial Task<nil> Catalog_TypOnly_IsSkipped(obj? O);

	[Doc("`skill` 工具在 cwd 為子目錄時仍列得出工作區根的技能。")]
	public partial Task<nil> SkillTool_ListsFromWorkspaceRoot(obj? O);

	[Doc("`skill` 工具能從工作區根載入技能正文。")]
	public partial Task<nil> SkillTool_LoadsFromWorkspaceRoot(obj? O);

	[Doc("`paths` 指到工作目錄以外（工作區根）也要能用，不再被 cwd 圍籬擋。")]
	public partial Task<nil> SkillTool_PathsOutsideCwd_Allowed(obj? O);

	[Doc("系統提示的技能清單段也要走同一套上層搜尋。")]
	public partial Task<nil> Prompt_SecSkills_FromUpwardRoot(obj? O);

	[Doc("系統提示的技能段有短期快取：TTL 內不重掃，`ClearCache` 後立刻生效。")]
	public partial Task<nil> PromptBuilder_SkillCache_Ttl(obj? O);

	[Doc("在指定目錄造一份帶 YAML 頭的 SKILL.md。")]
	private static partial void MkSkill(str Dir, str Name, str Description, str Body);
}
