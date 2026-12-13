namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
向人提問的工具（{{nameof(ToolNames.AskUser)}}）。

*接縫*：只認 {{nameof(IUserAsk)}}。界面用對話框、無界面模式用標準輸入、ACP 用客戶端能力，
工具不必知道自己在哪個前端。

*宿主沒有提問能力時*：回 `Skipped` 的結果，**不拋**；模型看到後應改用假設繼續，
而不是卡在等一個永遠不會來的回答上。

*權限*：只讀模式仍放行——提問不產生檔案或命令的副作用。
""")]
public partial class AskUserTool : ITool {
	[Doc("提問接縫；宿主未註冊時為 null。")]
	public IUserAsk? UserAsk {get;set;}

	[Doc("構造子；提問接縫可為 null。")]
	public partial AskUserTool(IUserAsk? UserAsk);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.AskUser,
		Description = """
			Ask the human a question and wait for the answer. `question` is the question text. `options` is an optional array of choices; each entry may be a string or an object `{label, description?}`. With options, the user is expected to pick one; without options, the user types a free-form answer. Returns `Selected: <label>` when an option was chosen, `Answer: <text>` for a free-form answer, or `Skipped: ...` when no user is available or the question was dismissed. A skipped question is not an error: continue with a stated assumption. Allowed in read-only mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "question": {
			      "type": "string",
			      "description": "Question to ask the user; must not be empty."
			    },
			    "options": {
			      "type": "array",
			      "description": "Optional choices. Each entry is a string or an object with `label` and optional `description`.",
			      "items": {
			        "oneOf": [
			          { "type": "string" },
			          {
			            "type": "object",
			            "properties": {
			              "label": { "type": "string" },
			              "description": { "type": "string" }
			            },
			            "required": ["label"]
			          }
			        ]
			      }
			    }
			  },
			  "required": ["question"]
			}
			""",
	};

	[Doc("執行一次提問。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
