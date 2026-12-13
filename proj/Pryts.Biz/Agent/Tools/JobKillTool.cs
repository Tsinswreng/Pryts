namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
終止背景任務（{{nameof(ToolNames.JobKill)}}）。

*殺整棵進程樹*：只殺 bash 會留下它啟動的孫進程（例如 `npm run dev` 底下的 node）。

*已結束的任務*：不是錯誤，回一句「已經結束」與退出碼即可，
因為模型可能與進程結束賽跑。
""")]
public partial class JobKillTool : ITool {
	[Doc("背景任務管理器；與 bash 工具共用同一個單例。")]
	public SvcJobs Jobs {get;set;}

	[Doc("構造子；任務管理器由容器注入。")]
	public partial JobKillTool(SvcJobs Jobs);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.JobKill,
		Description = """
			Terminate a running background `bash` job and its whole process tree (not just the bash process). Unknown or other-session job ids are returned as an error. Killing an already-finished job is not an error: the result reports that it already finished and includes its exit code. The optional `reason` is echoed back for the session log; it does not affect process handling.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "job_id": {
			      "type": "string",
			      "description": "Job id returned by the bash tool, e.g. `job-1`."
			    },
			    "reason": {
			      "type": "string",
			      "description": "Optional short reason, echoed back in the result."
			    }
			  },
			  "required": ["job_id"]
			}
			""",
	};

	[Doc("執行一次終止。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
