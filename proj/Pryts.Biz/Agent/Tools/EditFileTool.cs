namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
局部替換的工具（{{nameof(ToolNames.Edit)}}）。

*唯一匹配*：預設要求 `old` 在檔案裡恰好出現一次。零次或多次都回錯，
並在訊息裡帶上實際次數——模型才有依據補上下文或改用 `replaceAll`。

*換行風格*：檔案原本是 CRLF 就維持 CRLF，是 LF 就維持 LF。
模型給的 `old`／`new` 即使混用換行，也會先對齊檔案風格再比對，
避免「明明看得到卻匹配不到」。

*原子性*：先讀完整份、算好結果再寫回；匹配失敗時檔案一個位元組都不動。

*權限*：只讀模式下一律拒絕。
""")]
public partial class EditFileTool : ITool {
		[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Edit,
		Description = """
			Replace literal text in an existing UTF-8 text file. `old` must occur exactly once unless `replaceAll` is true. Zero matches or multiple matches return an error that reports the match count; the file is left unchanged in both cases. Line endings are preserved: a CRLF file stays CRLF, and `old`/`new` are normalized to the file's style before matching. The file must already exist (use write to create one); directories are rejected. Relative paths resolve against the session working directory. Paths outside the session working directory are rejected. Rejected with IsError in read-only permission mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "path": {
			      "type": "string",
			      "description": "Existing file to edit; relative paths resolve against the session working directory."
			    },
			    "old": {
			      "type": "string",
			      "description": "Exact literal text to replace. Must not be empty."
			    },
			    "new": {
			      "type": "string",
			      "description": "Replacement text; empty string deletes the match."
			    },
			    "replaceAll": {
			      "type": "boolean",
			      "description": "Replace every match instead of requiring exactly one. Defaults to false."
			    }
			  },
			  "required": ["path", "old", "new"]
			}
			""",
	};

	[Doc("執行一次改檔。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
