namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
按正則搜尋檔案內容（{{nameof(ToolNames.Grep)}}）。

*輸出形態*：`相對路徑:行號:內容`，一次命中一行。模型能直接拿去 read 或 edit。

*逐行匹配*：正則不跨行。跨行匹配需要把整個檔案讀進內存，
與「跳過超大檔」的目標衝突；且模型九成以上的需求是單行模式。

*跳過*：二進位檔（開頭 8 KiB 含 NUL）、大於 2 MiB 的檔案、
以及 `bin`／`obj`／`.git` 整個子樹。這些檔案要麼沒有可讀文字，
要麼一次就能吃掉整個結果預算。

*上限*：預設 100 筆、硬上限 1000 筆。正則本身有 2 秒匹配時限，
避免災難性回溯把一輪對話卡死。
""")]
public partial class GrepTool : ITool {
	[Doc("預設回傳的命中數上限。")]
	public const i32 DefaultMaxResults = 100;

	[Doc("`maxResults` 的硬上限。")]
	public const i32 MaxResultsCap = 1000;

	[Doc("單個檔案的大小上限（2 MiB）；超過直接跳過。")]
	public const i64 MaxFileBytes = 2 * 1024 * 1024;

	[Doc("單行輸出最多保留的字符數；超過就截斷，避免一行吃掉整個預算。")]
	public const i32 MaxLineChars = 2000;

	[Doc("一條命中的中間結果；先收集再排序，輸出才穩定。")]
	public class Hit {
		[Doc("相對會話工作目錄的路徑，分隔符為 `/`。")]
		public str File {get;set;} = "";

		[Doc("1-based 行號。")]
		public i64 Line {get;set;}

		[Doc("行內容；可能已被截斷。")]
		public str Text {get;set;} = "";
	}

		[Doc("輸出溢出時把全文落到會話目錄的服務；容器未註冊時為 null。")]
	public SvcSpill? Spill {get;set;}

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Grep,
		Description = """
			Search UTF-8 text file contents line by line with a .NET regular expression and return `relative/path:line:content`, one match per line. `pattern` is .NET regex syntax, not ripgrep syntax; it is matched against each line separately (no multiline matches) with a 2-second per-file match timeout. `path` may be a file or a directory (defaults to the session working directory); paths under the session spill directory are also allowed; paths outside those roots are rejected. When the result is truncated, the full match list is written under the session spill directory and its path is appended. Optional `glob` filters file names, e.g. `*.cs` (a pattern without `/` matches the basename at any depth). `ignoreCase` defaults to false. At most 100 results are returned by default (hard cap 1000); a trailing `[truncated: ...]` line reports when the cap was hit. Skips the `bin`, `obj` and `.git` directories, binary files (NUL byte in the first 8 KiB), and files larger than 2 MiB. An invalid regex is returned as an error. Returns nothing (not an error) when there is no match.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "pattern": {
			      "type": "string",
			      "description": ".NET regular expression to search for, applied to one line at a time."
			    },
			    "path": {
			      "type": "string",
			      "description": "File or directory to search. Defaults to the session working directory."
			    },
			    "glob": {
			      "type": "string",
			      "description": "Optional file-name filter, e.g. `*.cs` or `**/*.ts`. A pattern without `/` matches the basename at any depth."
			    },
			    "ignoreCase": {
			      "type": "boolean",
			      "description": "Case-insensitive matching. Defaults to false."
			    },
			    "maxResults": {
			      "type": "integer",
			      "description": "Maximum number of matching lines to return. Defaults to 100; values above 1000 are clamped."
			    }
			  },
			  "required": ["pattern"]
			}
			""",
	};

	[Doc("執行一次搜尋。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
