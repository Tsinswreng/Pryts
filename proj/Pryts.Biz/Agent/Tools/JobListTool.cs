namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
列出本會話的背景任務（{{nameof(ToolNames.JobList)}}）。

*看得到甚麼*：本會話用 `bash` 的 `run_in_background` 起的所有任務，
包含仍在跑與已結束的。已結束的不會自動消失，因為模型常需要回頭看退出碼。

*格式*：每行一個任務，以 TAB 分隔欄位，方便模型或程式解析。
""")]
public partial class JobListTool : ITool {
	[Doc("工具輸出的命令欄最多保留的字符數。")]
	public const i32 MaxCommandChars = 200;

	[Doc("背景任務管理器；與 bash 工具共用同一個單例。")]
	public SvcJobs Jobs {get;set;}

	[Doc("構造子；任務管理器由容器注入。")]
	public partial JobListTool(SvcJobs Jobs);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.JobList,
		Description = """
			List the background jobs started by the `bash` tool in this session, including running and finished ones. Each line is TAB-separated: job id, status (`running`, `exited` or `timed-out`), `exit=<code or null>`, `started=<ISO-8601 local time>`, `output=<N>chars`, and the original command (truncated to 200 characters). Finished jobs stay listed until the session ends. Other sessions' jobs are never shown. Returns `No background jobs in this session.` when the list is empty.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {}
			}
			""",
	};

	[Doc("執行一次列出。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
