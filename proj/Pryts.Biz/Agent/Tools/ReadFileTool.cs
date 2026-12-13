namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
讀取文字檔的工具（{{nameof(ToolNames.Read)}}）。

*輸出形態*：每行 `行號<TAB>內容`，行號從 1 起。帶行號是為了讓模型能直接引用位置，
不必自己數行。

*上限*：一次最多 2000 行或 256 KiB，先到者為準；超長單行截到 4000 字符。
截斷時在末尾附一行提示，告訴模型從哪個 offset 續讀。

*為何拒讀二進位*：含 NUL 的檔案當 UTF-8 解出來是一串替換字符，
模型只會得到垃圾；明確報錯比默默回垃圾好。
""")]
public partial class ReadFileTool : ITool {
	[Doc("預設最多回傳的行數。")]
	public const i32 DefaultLimit = 2000;

	[Doc("單次回傳的硬上限（字符數換算成 UTF-8 位元組）。")]
	public const i32 MaxBytes = 256 * 1024;

	[Doc("單行最多保留的字符數；超过就截断，避免一行吃掉整個預算。")]
	public const i32 MaxLineChars = 4000;

		[Doc("輸出溢出時把全文落到會話目錄的服務；容器未註冊時為 null。")]
	public SvcSpill? Spill {get;set;}

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Read,
		Description = """
			Read a UTF-8 text file and return line-numbered content. Each output line is `<line number>\t<content>`; line numbers are 1-based. Use offset and limit to page through large files. At most 2000 lines or 256 KiB (whichever comes first) are returned per call; when the result is truncated, a trailing `[truncated: ...]` line tells you which offset to use next. Lines longer than 4000 characters are truncated and marked. Binary files containing NUL bytes are refused with an error. Relative paths resolve against the session working directory. Directories are rejected; use glob or grep instead. Paths outside the session working directory are rejected; the session spill directory is also allowed. When the result is truncated, the full file text is written under the session spill directory and its path is appended.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "path": {
			      "type": "string",
			      "description": "File to read; relative paths resolve against the session working directory."
			    },
			    "offset": {
			      "type": "integer",
			      "description": "1-based line number to start from. Defaults to 1. Must be >= 1."
			    },
			    "limit": {
			      "type": "integer",
			      "description": "Maximum number of lines to return. Defaults to 2000; values above 2000 are clamped to 2000."
			    }
			  },
			  "required": ["path"]
			}
			""",
	};

	[Doc("執行一次讀檔。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
