namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
技能工具（{{nameof(ToolNames.Skill)}}）。

*不帶 name*：列出可用技能（名稱＋一句話說明），讓模型先看再決定要載入哪一個。
*帶 name*：載入該技能的 SKILL.md 正文，並附上同目錄其他檔案的名字（不附內容）。
需要其他檔案時模型再用 `read` 讀，避免一次把整個技能目錄塞進上下文。

*目錄*：由 `SkillRoots` 解析——顯式 `paths` 優先，其次環境變數 `PRYTS_SKILL_DIRS`，
最後由會話工作目錄逐層向上找 `.agents/skills`（最多 8 層，找到就停）。
`paths` 可以指到工作目錄以外（例如工作區根），本工具只讀 `SKILL.md`，不做寫入。
*兩個入口*：不帶 `name` 只列清單；帶 `name` 才載入正文與同目錄檔名。
""")]
public partial class SkillTool : ITool {
	[Doc("覆寫技能根目錄的環境變數名；實際解析交給 SkillRoots，這裡只保留給呼叫方參考。")]
	public const str EnvSkillDirs = Pryts.Biz.Agent.Skills.SkillRoots.EnvVar;

	[Doc("單次載入正文的字符上限；超過時截斷並附提示。")]
	public const i32 MaxBodyChars = 200_000;

	[Doc("技能說明的最大顯示長度；清單一行一項，太長會讓模型抓不到重點。")]
	public const i32 MaxDescriptionChars = 240;

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Skill,
		Description = """
			List or load a skill. Without `name`, lists every skill found under the skill roots as `name — description`. With `name`, loads that skill's SKILL.md body (YAML front matter removed) and a list of other file names in the same directory; file contents are not inlined, use `read` for those. Skill roots are resolved by searching `.agents/skills` from the session cwd upward (at most 8 levels, first hit wins); pass `paths` (array of directories) or set the `PRYTS_SKILL_DIRS` environment variable (OS path separator) to override. `paths` may point outside the session working directory. Unknown names return an error that lists the available names. Read-only allowed.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "name": {
			      "type": "string",
			      "description": "Skill name (from the SKILL.md YAML header) or its directory name. Omit to list available skills."
			    },
			    "paths": {
			      "type": "array",
			      "items": { "type": "string" },
			      "description": "Optional skill root directories. Relative paths resolve against the session working directory; absolute paths may point anywhere (for example the workspace root)."
			    }
			  }
			}
			""",
	};

	[Doc("執行一次列出或載入。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
