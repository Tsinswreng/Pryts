namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 ReadFileTool 的函數實現，聲明見 ReadFileTool.cs。
public partial class ReadFileTool {
	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。任何一項不合法都直接回填錯誤，不進檔案系統。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("path", out var RawPath, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetI64("offset", 1, out var Offset, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetI64("limit", DefaultLimit, out var Limit, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (Offset < 1) {
			return ToolOuts.Err("Argument `offset` must be >= 1; lines are 1-based.");
		}
		if (Limit < 1) {
			return ToolOuts.Err("Argument `limit` must be >= 1.");
		}
		Limit = Math.Min(Limit, DefaultLimit);

		// 2: 解析路徑並做存在性檢查。目錄與不存在的檔案是兩種不同的錯，分開說。
		if (!ToolPath.TryResolveInCwd(RawPath, Ctx.Cwd, Spill?.SessionsRoot, out var Full, out var PErr)) {
			return ToolOuts.Err(PErr!);
		}
		if (Directory.Exists(Full)) {
			return ToolOuts.Err($"Path is a directory, not a file: {Full}");
		}
		if (!File.Exists(Full)) {
			return ToolOuts.Err($"File not found: {Full}");
		}

		try {
			// 3: 以共享讀開啟，允許讀取正在被寫入的檔案（日誌、正在生成的輸出）。
			await using var Fs = new FileStream(
				Full
				,FileMode.Open
				,FileAccess.Read
				,FileShare.ReadWrite | FileShare.Delete
				,bufferSize: 8192
				,FileOptions.Asynchronous | FileOptions.SequentialScan
			);

			// 4: 二進位偵測。只看開頭 8 KiB：NUL 出現在這裡就足夠判定為二進位。
			var Head = new byte[8192];
			var HeadLen = await Fs.ReadAsync(Head.AsMemory(), Ct);
			if (Array.IndexOf(Head, (byte)0, 0, HeadLen) >= 0) {
				return ToolOuts.Err(
					$"Refusing to read binary file (contains NUL byte in the first {HeadLen} bytes): {Full}. "
					+ "Use a dedicated binary reader instead."
				);
			}
			Fs.Position = 0;

			// 5: 逐行讀。跳過 offset 之前的行，累積到 limit 或位元組上限為止。
			using var Reader = new StreamReader(
				Fs
				,new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
				,detectEncodingFromByteOrderMarks: true
				,bufferSize: 8192
				,leaveOpen: false
			);
			var Sb = new StringBuilder();
			i64 LineNo = 0;
			i64 Emitted = 0;
			i64 Bytes = 0;
			var Truncated = false;

			while (true) {
				var Line = await Reader.ReadLineAsync(Ct);
				if (Line is null) {
					break;
				}
				LineNo++;
				if (LineNo < Offset) {
					continue;
				}
				if (Emitted >= Limit) {
					Truncated = true;
					break;
				}

				var Text = ToolOuts.TruncateLine(Line, MaxLineChars);
				var Cost = Encoding.UTF8.GetByteCount(Text) + 1;
				// 至少放進第一行：否則一行超長時會回傳空內容，模型無從判斷檔案是否有東西。
				if (Emitted > 0 && Bytes + Cost > MaxBytes) {
					Truncated = true;
					break;
				}

				Sb.Append(LineNo.ToString().PadLeft(6)).Append('\t').Append(Text).Append('\n');
				Bytes += Cost;
				Emitted++;
			}

			// 6: 空結果要區分「檔案是空的」與「offset 超出範圍」，兩者的下一步不同。
			if (Emitted == 0) {
				if (LineNo == 0) {
					return ToolOuts.Ok("");
				}
				return ToolOuts.Ok(
					$"[offset {Offset} is past the end of the file; file has {LineNo} line(s)]"
				);
			}

			if (Truncated) {
				var Next = Offset + Emitted;
				Sb.Append($"[truncated: showing {Emitted} line(s) from line {Offset}; use offset={Next} to continue]\n");

				// 截斷時把整份檔案落檔；模型可用 read 讀回，不讓大輸出永久丟失。
				if (Spill is not null) {
					try {
						var FullText = await File.ReadAllTextAsync(Full, Ct);
						var R = await Spill.SpillAsync(Ctx.SessId, FullText, Ct);
						Sb.Append(R.Ok
							? SvcSpill.MkNotice(R) + "\n"
							: $"[spill failed: {R.Error}]\n");
					} catch (Exception ex) when (
						ex is IOException
						or UnauthorizedAccessException
						or System.Security.SecurityException
					) {
						Sb.Append($"[spill failed: {ex.Message}]\n");
					}
				}
			}
			return ToolOuts.Ok(Sb.ToString());
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return ToolOuts.Err($"Failed to read {Full}: {ex.Message}");
		}
	}
}
