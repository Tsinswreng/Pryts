namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
讀取背景任務輸出（{{nameof(ToolNames.JobOutput)}}）。

*增量讀*：`since` 是字符偏移，回傳 `since` 之後的新輸出與 `next` 偏移；
把 `next` 傳回下一次呼叫即可只讀新增部分。讀取不消耗輸出，
同一偏移重讀會得到相同文字。

*等待*：`wait=true` 時阻塞到任務結束或 `timeout_ms` 到；等待逾時不算錯誤，
任務仍在跑，模型可以再讀一次。
""")]
public partial class JobOutputTool : ITool {
	[Doc("`wait=true` 時的預設等待毫秒數。")]
	public const i64 DefaultWaitMs = 30_000;

	[Doc("`timeout_ms` 的硬上限。")]
	public const i64 MaxWaitMs = 120_000;

	[Doc("背景任務管理器；與 bash 工具共用同一個單例。")]
	public SvcJobs Jobs {get;set;}

	[Doc("構造子；任務管理器由容器注入。")]
	public partial JobOutputTool(SvcJobs Jobs);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.JobOutput,
		Description = """
			Read output accumulated by a background `bash` job. The first line is a status header `[job-<id> <running|exited|timed-out> exit=<code> since=<n> next=<m>]`; the rest is the job's merged stdout/stderr from character offset `since` to the current end. Reads are non-destructive: feed the reported `next` back as `since` to read only new output. `since` defaults to 0. With `wait=true` the call blocks until the job finishes or `timeout_ms` elapses (default 30000, hard cap 120000; a timed-out wait is not an error and leaves the job running). A trailing `[still running after wait timeout]` line is added when that happens. Unknown or other-session job ids are returned as an error.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "job_id": {
			      "type": "string",
			      "description": "Job id returned by the bash tool, e.g. `job-1`."
			    },
			    "since": {
			      "type": "integer",
			      "description": "Character offset to start reading from. Defaults to 0; negative values are clamped to 0."
			    },
			    "wait": {
			      "type": "boolean",
			      "description": "Block until the job finishes or the wait times out. Defaults to false."
			    },
			    "timeout_ms": {
			      "type": "integer",
			      "description": "Maximum wait in milliseconds when wait=true. Defaults to 30000; values above 120000 are clamped."
			    }
			  },
			  "required": ["job_id"]
			}
			""",
	};

	[Doc("執行一次讀取。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
