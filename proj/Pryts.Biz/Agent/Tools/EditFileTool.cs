namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
局部替換的工具（{{nameof(ToolNames.Edit)}}）。

*唯一匹配*：預設要求 `old` 在檔案裡恰好出現一次。零次或多次都回錯，
並在訊息裡帶上實際次數——模型才有依據補上下文或改用 `replaceAll`。

*換行風格只對齊被替換的片段*：檔案裡其餘位元組一律原樣保留,
不做整檔歸一——混合換行的檔案替換一小段後, 未觸碰的區域仍是原樣。
匹配時先把 `old` 對齊到「命中位置鄰近的換行風格」再比較
(模型給的 `old` 可能與檔案的 CRLF/LF 不一致, 不對齊就會「明明看得到卻匹配不到」);
`new` 的換行也按同一風格寫回。

*原子性*：先讀完整份、算好結果再寫回；匹配失敗時檔案一個位元組都不動。

*權限*：只讀模式下一律拒絕。
""")]
public partial class EditFileTool : ITool {
	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Edit,
		Description = """
			Replace literal text in an existing UTF-8 text file. `old` must occur exactly once unless `replaceAll` is true. Zero matches or multiple matches return an error that reports the match count; the file is left unchanged in both cases. Only the replaced span is newline-normalized: the rest of the file is preserved byte-for-byte (a file with mixed line endings keeps its untouched regions unchanged). `old`/`new` are aligned to the newline style found around the match (CRLF or LF) before matching and writing, so a mismatch in the model's line endings still matches. The file must already exist (use write to create one); directories are rejected. Relative paths resolve against the session working directory. Paths outside the session working directory are rejected. Rejected with IsError in read-only permission mode.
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

	[Doc("把任意換行風格統一成指定的換行；先用 LF 中轉，避免 CRLF 被拆成兩個換行。")]
	private static partial str NormalizeNewlines(str S, str Newline);

	[Doc($$"""
	定位 `old` 的全部出現(含換行對齊後的形態), 並回傳每個匹配處鄰近的換行風格。
	#Rtn[(位置, 長度, 該處換行風格)的清單, 按位置排序; 空清單=沒有匹配。]
	""")]
	private static partial IList<(i64 Start, i64 Len, str Newline)> LocateMatches(str Text, str Old);

	[Doc("把 Needle 在 Haystack 的全部不重疊命中收進清單; Newline 是該批命中統一的換行風格。")]
	private static partial void CollectExact(str Text, str Needle, str Newline, List<(i64, i64, str)> Into);
}
