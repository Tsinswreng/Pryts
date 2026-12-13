namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
執行 bash 命令（{{nameof(ToolNames.Bash)}}）。

*一次呼叫一個進程*：用 `bash -c <command>` 執行，工作目錄是會話工作目錄。
每條命令都在新的 shell 裡跑，不保留環境變數與當前目錄——
需要 `cd` 就在命令裡寫，與 dsh 的行為一致。

*輸出*：stdout 與 stderr 合併成一路（模型關心的是「發生了甚麼」，
不關心它從哪個文件描述符來），末尾附退出碼。輸出超過 1,000,000 字符會截斷。

*超時*：`timeout_ms` 預設 120000、上限 600000；`0` 表示不設超時。
超時會殺掉整個進程樹，不只殺 bash 本身，否則孫進程會殘留。

*背景*：`run_in_background=true` 立刻回任務 id，之後用 `job_output` 讀輸出、
`job_kill` 終止。背景任務沒有預設超時。

*Windows 的 bash*：必須在 PATH 上找得到 `bash.exe`（Git for Windows 自帶）。
找不到時回明確錯誤並說明怎麼裝；不會退回 cmd 或 PowerShell。

*權限*：只讀模式下一律拒絕。
""")]
public partial class BashTool : ITool {
	[Doc("預設超時毫秒數。")]
	public const i64 DefaultTimeoutMs = 120_000;

	[Doc("超時毫秒數的硬上限。")]
	public const i64 MaxTimeoutMs = 600_000;

	[Doc("前台輸出的字符上限。")]
	public const i32 MaxOutputChars = 1_000_000;

	[Doc("合併輸出的緩衝；stdout／stderr 的讀取執行緒共用同一份。")]
	public class OutputBuf {
		[Doc("保護下列兩個欄位；兩個 `DataReceived` 回調會在執行緒池上並行進來。")]
		public readonly obj Gate = new();

		[Doc("累積的輸出（受上限保護）。")]
		public readonly StringBuilder Sb = new();

		[Doc("完整輸出；不受上限保護，截斷時用它落檔。")]
		public readonly StringBuilder Full = new();

		[Doc("是否已因上限被截斷。")]
		public bool Truncated;
	}

	[Doc("背景任務管理器；由容器注入單例，前台執行不使用。")]
	public SvcJobs Jobs {get;set;}

	[Doc("構造子；背景任務要交給共享的管理器。")]
	public partial BashTool(SvcJobs Jobs);

		[Doc("輸出溢出時把全文落到會話目錄的服務；容器未註冊時為 null。")]
	public SvcSpill? Spill {get;set;}

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Bash,
		Description = """
			Execute a command with `bash -c` and return merged stdout/stderr followed by the exit code. Working directory is the session working directory; use `cd` inside the command to change it. Each call is a fresh shell, so environment variables and the current directory do not persist between calls. `timeout_ms` defaults to 120000 and is capped at 600000; `0` disables the timeout. On timeout (or cancellation) the whole process tree is killed, not just bash. With `run_in_background=true` the call returns a job id immediately; background jobs have no default timeout, and you read/kill them with `job_output`/`job_kill`. Output is merged and capped at 1,000,000 characters; a trailing `[output truncated: ...]` line reports when the cap was hit, and the full output is written under the session spill directory with its path appended. On Windows, `bash.exe` must be on PATH (Git for Windows provides it); otherwise the call returns an explicit error explaining how to fix it. Rejected with IsError in read-only permission mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "command": {
			      "type": "string",
			      "description": "Bash command to execute. Runs as `bash -c <command>` in the session working directory."
			    },
			    "timeout_ms": {
			      "type": "integer",
			      "description": "Timeout in milliseconds. Defaults to 120000; values above 600000 are clamped; 0 disables the timeout."
			    },
			    "run_in_background": {
			      "type": "boolean",
			      "description": "Return a job id immediately instead of waiting. Defaults to false."
			    }
			  },
			  "required": ["command"]
			}
			""",
	};

	[Doc("執行一次命令。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
