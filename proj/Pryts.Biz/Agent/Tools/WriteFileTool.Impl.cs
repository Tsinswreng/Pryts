namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 WriteFileTool 的函數實現，聲明見 WriteFileTool.cs。
public partial class WriteFileTool {
	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 權限先於一切。只讀模式下不該因為參數錯而洩漏「本來可以寫」的假象。
		if (Ctx.Perm == EPermMode.ReadOnly) {
			return ToolOuts.Err(
				"Permission denied: the current permission mode is ReadOnly. "
				+ "Writing files requires Full mode."
			);
		}

		// 2: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("path", out var RawPath, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetStr("content", out var Content, out var E2)) {
			return ToolOuts.Err(E2!);
		}

		// 3: 解析路徑。目錄不能被覆蓋成檔案。
		if (!ToolPath.TryResolveInCwd(RawPath, Ctx.Cwd, out var Full, out var PErr)) {
			return ToolOuts.Err(PErr!);
		}
		if (Directory.Exists(Full)) {
			return ToolOuts.Err($"Path is a directory, not a file: {Full}");
		}

		try {
			// 4: 建立上層目錄。根目錄沒有上層時 GetDirectoryName 回空，跳過。
			var Dir = System.IO.Path.GetDirectoryName(Full);
			if (!string.IsNullOrEmpty(Dir)) {
				Directory.CreateDirectory(Dir);
			}

			// 5: 寫入。無 BOM 的 UTF-8，與倉庫既有檔案一致。
			await File.WriteAllTextAsync(Full, Content, new UTF8Encoding(false), Ct);

			var Bytes = Encoding.UTF8.GetByteCount(Content);
			return ToolOuts.Ok($"Wrote {Bytes} byte(s) to {Full}");
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return ToolOuts.Err($"Failed to write {Full}: {ex.Message}");
		}
	}
}
