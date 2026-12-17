namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Biz.Agent;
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

		// 3: 單檔大小上限(照 GrepTool 的做法)。掃到截斷點的成本隨檔案大小線性增長,
		//    超大檔明確拒絕並指路 grep, 比默默掃完一份用不上的檔案更省。
		try {
			var Info = new FileInfo(Full);
			if (Info.Exists && Info.Length > MaxFileBytes) {
				return ToolOuts.Err(
					$"Refusing to read file of {Info.Length} bytes (limit {MaxFileBytes}): {Full}. "
					+ "Use grep with a narrow pattern to locate content in it instead."
				);
			}
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			// 取不到大小(競態刪除、權限)不攔: 後面開檔自然會給出可讀的失敗。
		}

		try {
			// 4: 共用開檔入口(共享讀＋UTF-8＋BOM 偵測); 參數只有一個出處。
			await using var Fs = TextFileOpen.OpenSharedRead(Full);

			// 5: 二進位偵測。只看開頭 8 KiB：NUL 出現在這裡就足夠判定為二進位。
			if (await TextFileOpen.HeadHasNulAsync(Fs, Ct)) {
				return ToolOuts.Err(
					$"Refusing to read binary file (contains NUL byte in the first {TextFileOpen.HeadProbeBytes} bytes): {Full}. "
					+ "Use a dedicated binary reader instead."
				);
			}

			// 6: 逐行讀。跳過 offset 之前的行，累積到 limit 或位元組上限為止。
			using var Reader = TextFileOpen.MkReader(Fs);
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

			// 7: 空結果要區分「檔案是空的」與「offset 超出範圍」，兩者的下一步不同。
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

				// 8: 截斷時把全文「串流」落檔——逐行邊讀邊寫 spill 檔,
				//    不把整份檔案讀進記憶體(ReadAllTextAsync 的舊做法在數 GiB 的檔案上會 OOM)。
				Sb.Append(await SpillWholeFileAsync(Full, Ctx.SessId, Ct));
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

	private partial async Task<str> SpillWholeFileAsync(str Full, str SessId, CT Ct) {
		// 1: 沒有落檔服務就只提示截斷, 不落檔。
		if (Spill is null) {
			return "";
		}
		try {
			// 2: 重開一次檔(共享讀)從頭串流複製到 spill; ToolSpillStream 逐行寫、
			//    週期性 flush, 記憶體佔用與檔案大小無關。
			await using var Fs = TextFileOpen.OpenSharedRead(Full);
			using var Reader = TextFileOpen.MkReader(Fs);
			var Stream = ToolSpillStream.Open(Spill, SessId, out var OpenErr);
			if (Stream is null) {
				return $"[spill failed: {OpenErr}]\n";
			}
			await using (Stream) {
				while (true) {
					var Line = await Reader.ReadLineAsync(Ct);
					if (Line is null) {
						break;
					}
					await Stream.WriteLineAsync(Line, Ct);
				}
				// 3: 一定保留: 會走到這裡的前提就是結果被截斷, spill 檔是模型取回全文的唯一途徑。
				var R = await Stream.FinishAsync(Keep: true, Ct);
				return R.Ok
					? SvcSpill.MkNotice(R) + "\n"
					: $"[spill failed: {R.Error}]\n";
			}
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return $"[spill failed: {ex.Message}]\n";
		}
	}
}
