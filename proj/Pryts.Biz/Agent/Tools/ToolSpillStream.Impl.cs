namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Biz.Agent;

// 實現文件：只放 ToolSpillStream 的函數實現，聲明見 ToolSpillStream.cs。
public sealed partial class ToolSpillStream {
	[Doc("每次 flush 的字符門檻；不是硬上限，只是避免每行都碰磁碟。")]
	const i64 FlushEveryChars = 64 * 1024;

	public static partial ToolSpillStream? Open(SvcSpill Spill, str SessId, out str? Err) {
		// 1: 路徑拼裝與 SessId 校驗走 SvcSpillExtn——與 SpillAsync 同一個出處,
		//    兩條寫入路徑不會各自漂移。
		Err = null;
		if(!SvcSpillExtn.TryMkSpillPath(Spill, SessId, out var FilePath, out var PathErr)) {
			Err = PathErr;
			return null;
		}
		try {
			var Fs = new FileStream(
				FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read
				,8192, FileOptions.Asynchronous
			);
			var R = new ToolSpillStream {
				Path = FilePath,
				// 行尾一律 LF: StreamWriter 的默認 NewLine 跟隨操作系統(Windows 上是 CRLF),
				// 逐行串流複製下來的內容會與原檔的 LF 不一致, read 讀回時位元組比對就失真。
				Writer = new StreamWriter(Fs, new UTF8Encoding(false)) {
					AutoFlush = false,
					NewLine = "\n",
				},
			};
			return R;
		} catch (Exception Ex) when (
			Ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
			or ArgumentException
			or NotSupportedException
		) {
			Err = Ex.Message;
			return null;
		}
	}

	public partial async Task WriteLineAsync(str Line, CT Ct) {
		if (Writer is null) {
			return;
		}
		await Writer.WriteLineAsync(Line.AsMemory(), Ct);
		Chars += Line.Length + 1;
		if (Chars - LastFlushChars >= FlushEveryChars) {
			await Writer.FlushAsync(Ct);
			LastFlushChars = Chars;
		}
	}

	public partial async Task<SvcSpill.SpillResult> FinishAsync(bool Keep, CT Ct) {
		var Path = this.Path;
		if (Writer is not null) {
			try {
				await Writer.FlushAsync(Ct);
				await Writer.DisposeAsync();
			} finally {
				Writer = null;
			}
		}
		if (!Keep) {
			try {
				if (!str.IsNullOrWhiteSpace(Path) && File.Exists(Path)) {
					File.Delete(Path);
				}
			} catch (IOException) {
				// 清理失敗不掩蓋呼叫方的主要流程。
			}
			return new SvcSpill.SpillResult { Ok = false, Error = "not truncated" };
		}
		var Size = 0L;
		try {
			Size = new FileInfo(Path).Length;
		} catch (IOException) {
			// 檔案剛被移除或無法讀大小時仍回路徑；呼叫方可用 read 再試。
		}
		return new SvcSpill.SpillResult {
			Ok = true,
			Path = Path,
			SizeBytes = Size,
			CharCount = Chars,
		};
	}

	public partial async ValueTask DisposeAsync() {
		if (Writer is not null) {
			try {
				await Writer.DisposeAsync();
			} finally {
				Writer = null;
			}
		}
	}
}
