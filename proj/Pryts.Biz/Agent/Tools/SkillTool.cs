namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
技能工具（{{nameof(ToolNames.Skill)}}）。

*不帶 name*：列出可用技能（名稱＋一句話說明），讓模型先看再決定要載入哪一個。
*帶 name*：載入該技能的 SKILL.md 正文，並附上同目錄其他檔案的名字（不附內容）。
需要其他檔案時模型再用 `read` 讀，避免一次把整個技能目錄塞進上下文。

*目錄*：預設 `{會話工作目錄}/.agents/skills`；可用 `paths` 參數指定多個根目錄，
或用環境變數 `PRYTS_SKILL_DIRS`（多個以作業系統的路徑分隔符隔開）。
*兩個入口*：不帶 `name` 只列清單；帶 `name` 才載入正文與同目錄檔名。
""")]
public partial class SkillTool : ITool {
	[Doc("技能根目錄的預設上層目錄名（相對於會話工作目錄）。")]
	public const str DefaultSkillsDir = ".agents";

	[Doc("技能根目錄的預設子目錄名。")]
	public const str DefaultSkillsSubDir = "skills";

	[Doc("覆寫技能根目錄的環境變數名；多個以作業系統的路徑分隔符隔開。")]
	public const str EnvSkillDirs = "PRYTS_SKILL_DIRS";

	[Doc("單次載入正文的字符上限；超過時截斷並附提示。")]
	public const i32 MaxBodyChars = 200_000;

	[Doc("技能說明的最大顯示長度；清單一行一項，太長會讓模型抓不到重點。")]
	public const i32 MaxDescriptionChars = 240;

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Skill,
		Description = """
			List or load a skill. Without `name`, lists every skill found under the skill roots as `name — description`. With `name`, loads that skill's SKILL.md body (YAML front matter removed) and a list of other file names in the same directory; file contents are not inlined, use `read` for those. Skill roots default to `<session cwd>/.agents/skills`; pass `paths` (array of directories) or set the `PRYTS_SKILL_DIRS` environment variable (OS path separator) to override. Unknown names return an error that lists the available names. Read-only allowed.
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
			      "description": "Optional skill root directories. Relative paths resolve against the session working directory; paths outside it are rejected."
			    }
			  }
			}
			""",
	};

	[Doc("執行一次列出或載入。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
