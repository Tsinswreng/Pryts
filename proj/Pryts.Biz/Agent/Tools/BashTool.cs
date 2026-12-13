namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using System.Text;
using Pryts.Core.Agent;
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

	[Doc("引擎配置；命令閘門的開關與規則從這裡取。容器未註冊時為 null，視為不啟用閘門。")]
	public IAgentCfgSrc? Cfg {get;set;}

	[Doc("命令閘門的一條規則。")]
	public class CmdGateRule {
		[Doc("正則表達式；對整條命令做不區分大小寫的匹配。")]
		public str Pattern {get;set;} = "";

		[Doc("命中時給模型看的危險原因。")]
		public str Note {get;set;} = "";
	}

	[Doc("構造子；背景任務要交給共享的管理器。")]
	public partial BashTool(SvcJobs Jobs);

		[Doc("輸出溢出時把全文落到會話目錄的服務；容器未註冊時為 null。")]
	public SvcSpill? Spill {get;set;}

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Bash,
		Description = """
			Execute a command with `bash -c` and return merged stdout/stderr followed by the exit code. Working directory is the session working directory; use `cd` inside the command to change it. Each call is a fresh shell, so environment variables and the current directory do not persist between calls. `timeout_ms` defaults to 120000 and is capped at 600000; `0` disables the timeout. On timeout (or cancellation) the whole process tree is killed, not just bash. With `run_in_background=true` the call returns a job id immediately; background jobs have no default timeout, and you read/kill them with `job_output`/`job_kill`. Output is merged and capped at 1,000,000 characters; a trailing `[output truncated: ...]` line reports when the cap was hit, and the full output is written under the session spill directory with its path appended. On Windows, `bash.exe` must be on PATH (Git for Windows provides it); otherwise the call returns an explicit error explaining how to fix it. Rejected with IsError in read-only permission mode. Before execution a command gate blocks dangerous commands such as git writes, `rm -rf`, `del /s`, `format`, `shutdown`, `chmod 777`, `curl ... | sh`, and raw disk writes; read-only commands are allowed. Set `allow_dangerous: true` only when you are certain; the result is marked `[已繞過閘門]` and a warning is logged.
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
			    },
			    "allow_dangerous": {
			      "type": "boolean",
			      "description": "Run even if the command matches a dangerous command-gate rule. Use only when you are certain; the result is marked as bypassed. Defaults to false."
			    }
			  },
			  "required": ["command"]
			}
			""",
	};

	[Doc("執行一次命令。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);

	[Doc("檢查命令是否命中危險規則；回傳 false 表示必須拒絕。")]
	private partial bool TryCmdGate(
		str Command
		,bool AllowDangerous
		,out str? BlockError
		,out str? BypassNotice
	);

	[Doc("內建預設規則；配置為空串時使用。")]
	private static partial IList<CmdGateRule> DefaultCmdGateRules();

	[Doc("解析配置裡的規則 JSON；壞掉時記警告並退回預設。")]
	private static partial IList<CmdGateRule> ParseCmdGateRules(str Raw);

	[Doc("用規則清單比對命令；命中時回傳該規則。")]
	private static partial bool TryMatchCmdGate(
		IList<CmdGateRule> Rules
		,str Command
		,out CmdGateRule? Hit
	);
}
