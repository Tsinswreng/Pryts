namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 EditFileTool 的函數實現，聲明見 EditFileTool.cs。
public partial class EditFileTool {
	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 權限先於一切。
		if (Ctx.Perm == EPermMode.ReadOnly) {
			return ToolOuts.Err(
				"Permission denied: the current permission mode is ReadOnly. "
				+ "Editing files requires Full mode."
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
		if (!A.TryGetStr("old", out var Old, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetStr("new", out var New, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (!A.TryGetBool("replaceAll", false, out var ReplaceAll, out var E4)) {
			return ToolOuts.Err(E4!);
		}
		if (Old.Length == 0) {
			return ToolOuts.Err("Argument `old` must not be empty; an empty needle matches everywhere.");
		}

		// 3: 解析路徑並確認是可讀的既有檔案。
		if (!ToolPath.TryResolveInCwd(RawPath, Ctx.Cwd, out var Full, out var PErr)) {
			return ToolOuts.Err(PErr!);
		}
		if (Directory.Exists(Full)) {
			return ToolOuts.Err($"Path is a directory, not a file: {Full}");
		}
		if (!File.Exists(Full)) {
			return ToolOuts.Err($"File not found: {Full}. Use `write` to create a new file.");
		}

		try {
			// 4: 讀原始位元組，保留 BOM 的有無；解碼後再算匹配。
			var Raw = await File.ReadAllBytesAsync(Full, Ct);
			var HasBom = Raw.Length >= 3
				&& Raw[0] == 0xEF && Raw[1] == 0xBB && Raw[2] == 0xBF;
			var BomLen = HasBom ? 3 : 0;
			var Text = new UTF8Encoding(false).GetString(Raw, BomLen, Raw.Length - BomLen);

			// 5: 對齊換行風格。先判斷檔案用哪一種，再把 old/new 正規化過去。
			var Newline = Text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
			var OldAligned = NormalizeNewlines(Old, Newline);
			var NewAligned = NormalizeNewlines(New, Newline);

			// 6: 先試原樣，再試對齊後的字串；兩者相同時不重複計。
			var Needle = Old;
			var Count = CountOccurrences(Text, Needle);
			if (Count == 0 && OldAligned != Old) {
				Needle = OldAligned;
				Count = CountOccurrences(Text, Needle);
			}

			// 7: 匹配數不是 1（且未允許全替換）就回錯，且不寫檔。
			if (Count == 0) {
				return ToolOuts.Err(
					$"`old` was not found in {Full} (0 occurrences). "
					+ "Check the exact text, including indentation and line endings. The file was not modified."
				);
			}
			if (!ReplaceAll && Count > 1) {
				return ToolOuts.Err(
					$"`old` matches {Count} times in {Full}; provide more surrounding context "
					+ "or set `replaceAll` to true. The file was not modified."
				);
			}

			// 8: 替換。replaceAll 時一次換掉全部；否則只有一處，Replace 與定點替換等價。
			var Replaced = Text.Replace(Needle, NewAligned, StringComparison.Ordinal);

			// 9: 寫回，保留原本的 BOM 有無。
			var Body = new UTF8Encoding(false).GetBytes(Replaced);
			if (HasBom) {
				var Out = new byte[3 + Body.Length];
				Out[0] = 0xEF;
				Out[1] = 0xBB;
				Out[2] = 0xBF;
				Buffer.BlockCopy(Body, 0, Out, 3, Body.Length);
				await File.WriteAllBytesAsync(Full, Out, Ct);
			} else {
				await File.WriteAllBytesAsync(Full, Body, Ct);
			}

			return ToolOuts.Ok($"Replaced {Count} occurrence(s) in {Full}");
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return ToolOuts.Err($"Failed to edit {Full}: {ex.Message}");
		}
	}

	[Doc("把任意換行風格統一成指定的換行；先用 LF 中轉，避免 CRLF 被拆成兩個換行。")]
	static str NormalizeNewlines(str S, str Newline) {
		if (Newline == "\n") {
			return S.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
		}
		return S.Replace("\r\n", "\n", StringComparison.Ordinal)
			.Replace('\r', '\n')
			.Replace("\n", Newline, StringComparison.Ordinal);
	}

	[Doc("數不重疊的出現次數；`needle` 由調用方保證非空。")]
	static i64 CountOccurrences(str Haystack, str Needle) {
		i64 Count = 0;
		var Idx = 0;
		while (true) {
			var Hit = Haystack.IndexOf(Needle, Idx, StringComparison.Ordinal);
			if (Hit < 0) {
				break;
			}
			Count++;
			Idx = Hit + Needle.Length;
		}
		return Count;
	}
}
