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

			// 5: 定位匹配(含換行對齊的兩種形態), 每個匹配處帶它鄰近的換行風格。
			var Matches = LocateMatches(Text, Old);

			// 6: 匹配數不是 1（且未允許全替換）就回錯，且不寫檔。
			if (Matches.Count == 0) {
				return ToolOuts.Err(
					$"`old` was not found in {Full} (0 occurrences). "
					+ "Check the exact text, including indentation and line endings. The file was not modified."
				);
			}
			if (!ReplaceAll && Matches.Count > 1) {
				return ToolOuts.Err(
					$"`old` matches {Matches.Count} times in {Full}; provide more surrounding context "
					+ "or set `replaceAll` to true. The file was not modified."
				);
			}

			// 7: 逐段重建。未觸碰的區間原樣複製(不做整檔歸一——混合換行檔的其他區域保持原樣);
			//    每個被替換片段的 `new` 按該處鄰近風格對齊換行。
			var Sb = new StringBuilder(Text.Length);
			i64 Cursor = 0;
			foreach (var (Start, Len, Newline) in Matches) {
				// 先補上「上一個匹配結束到本匹配開始」之間的原文, 一個字符不改。
				if (Start > Cursor) {
					Sb.Append(Text[(int)Cursor..(int)Start]);
				}
				Sb.Append(NormalizeNewlines(New, Newline));
				Cursor = Start + Len;
			}
			if (Cursor < Text.Length) {
				Sb.Append(Text[(int)Cursor..]);
			}

			// 8: 寫回，保留原本的 BOM 有無。
			var Body = new UTF8Encoding(false).GetBytes(Sb.ToString());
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

			return ToolOuts.Ok($"Replaced {Matches.Count} occurrence(s) in {Full}");
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return ToolOuts.Err($"Failed to edit {Full}: {ex.Message}");
		}
	}

	private static partial str NormalizeNewlines(str S, str Newline) {
		if (Newline == "\n") {
			return S.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
		}
		return S.Replace("\r\n", "\n", StringComparison.Ordinal)
			.Replace('\r', '\n')
			.Replace("\n", Newline, StringComparison.Ordinal);
	}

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

	private static partial IList<(i64 Start, i64 Len, str Newline)> LocateMatches(str Text, str Old) {
		// 1: 先按原樣找; 模型多數時候貼的就是檔案原文(含正確換行)。
		var Matches = new List<(i64, i64, str)>();
		CollectExact(Text, Old, Old, Matches);

		// 2: 原樣零命中才試對齊後的形態。檔案整體可能是 CRLF 或 LF,
		//    兩種對齊各試一次; 與原樣相同的那種不必重複。
		if (Matches.Count == 0) {
			var OldLf = NormalizeNewlines(Old, "\n");
			var OldCrlf = NormalizeNewlines(Old, "\r\n");
			// 檔案裡實際出現哪種換行, 就用哪種對齊形態去找; 都有的混合檔兩種都試,
			// 各自的命中處帶各自風格——未觸碰區域的混合風格不受影響。
			if (OldCrlf != Old && Text.Contains("\r\n", StringComparison.Ordinal)) {
				CollectExact(Text, OldCrlf, "\r\n", Matches);
			}
			if (Matches.Count == 0 && OldLf != Old && Text.Contains('\n')) {
				CollectExact(Text, OldLf, "\n", Matches);
			}
		}
		// 3: 按位置排序, 讓調用方能線性掃描重建。
		Matches.Sort((X, Y) => X.Item1.CompareTo(Y.Item1));
		return Matches;
	}

	[Doc("把 Needle 在 Haystack 的全部不重疊命中收進清單; Newline 是該批命中統一的換行風格。")]
	private static partial void CollectExact(str Text, str Needle, str Newline, List<(i64, i64, str)> Into) {
		var Idx = 0;
		while (true) {
			var Hit = Text.IndexOf(Needle, Idx, StringComparison.Ordinal);
			if (Hit < 0) {
				return;
			}
			Into.Add((Hit, Needle.Length, Newline));
			Idx = Hit + Needle.Length;
		}
	}
}
