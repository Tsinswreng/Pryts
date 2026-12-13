namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
按 glob 模式找檔（{{nameof(ToolNames.Glob)}}）。

*只回檔案*：目錄不列入結果。要找目錄用 `ls`（bash）或 `grep -l` 之類；
本工具的存在意義是「給我檔案路徑清單」，混進目錄只會讓模型多一層過濾。

*跳過*：`bin`、`obj`、`.git` 三個目錄與其全部子樹（見 {{nameof(FileWalk)}}）。

*排序與上限*：結果按相對路徑字典序排列，預設最多 200 筆、硬上限 2000 筆。
超過時在末尾附提示；要更多請縮小 `path` 或加更具體的模式。
""")]
public partial class GlobTool : ITool {
	[Doc("預設回傳的檔案數上限。")]
	public const i32 DefaultLimit = 200;

	[Doc("`limit` 的硬上限；超過一律夾到這個值。")]
	public const i32 MaxLimit = 2000;

		[Doc("輸出溢出時把全文落到會話目錄的服務；容器未註冊時為 null。")]
	public SvcSpill? Spill {get;set;}

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.Glob,
		Description = """
			Find files (not directories) under `path` whose relative path matches a glob `pattern`. Syntax: `*` matches within one path segment, `?` matches one character, `**` matches any number of segments, and `[...]` is a character class (`!` negates). A pattern without `/` matches the file name at any depth (so `*.cs` searches the whole tree); a pattern with `/` is anchored at `path` (so `src/*.cs` is one level deep, `src/**/*.cs` is recursive). The directories `bin`, `obj` and `.git` are always skipped. Results are sorted by relative path and capped at 200 by default (hard cap 2000); a trailing `[truncated: ...]` line reports when the cap was hit. Relative `path` resolves against the session working directory; paths under the session spill directory are also allowed; paths outside those roots are rejected. When the result is truncated, the full path list is written under the session spill directory and its path is appended. Returns nothing (not an error) when no file matches.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "pattern": {
			      "type": "string",
			      "description": "Glob pattern, e.g. `**/*.cs` or `*.md`. Backslashes are treated as path separators."
			    },
			    "path": {
			      "type": "string",
			      "description": "Directory to search in. Defaults to the session working directory."
			    },
			    "limit": {
			      "type": "integer",
			      "description": "Maximum number of paths to return. Defaults to 200; values above 2000 are clamped."
			    }
			  },
			  "required": ["pattern"]
			}
			""",
	};

	[Doc("執行一次找檔。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
