namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
整檔寫入的工具（{{nameof(ToolNames.Write)}}）。

*語義*：建立或完全覆蓋。不存在的上層目錄會自動建立，
因為模型常常要寫「新模組的第一個檔案」，強迫它先呼叫別的工具只是多一輪。

*編碼*：UTF-8、不帶 BOM。內容原樣寫入，不做換行風格轉換——
那會讓模型以為自己寫進去的位元組與檔案裡的一致，實際上被改過。

*權限*：只讀模式下一律拒絕，並在訊息裡說明當前模式。
""")]
public partial class WriteFileTool : ITool {
		[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Write,
		Description = """
			Create or fully replace a UTF-8 text file. Parent directories are created automatically, so a nested new file needs no separate mkdir. The content is written exactly as given (UTF-8, no BOM, no newline normalization). Relative paths resolve against the session working directory. Replacing a directory is an error. Paths outside the session working directory are rejected. Rejected with IsError in read-only permission mode. Prefer edit for a small change to an existing file.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "path": {
			      "type": "string",
			      "description": "File to create or replace; relative paths resolve against the session working directory."
			    },
			    "content": {
			      "type": "string",
			      "description": "Full UTF-8 text content to write. May be empty."
			    }
			  },
			  "required": ["path", "content"]
			}
			""",
	};

	[Doc("執行一次寫檔。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
