namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Biz.Agent;

// 實現文件：只放 ToolSpillStream 的函數實現，聲明見 ToolSpillStream.cs。
public sealed partial class ToolSpillStream {
	[Doc("每次 flush 的字符門檻；不是硬上限，只是避免每行都碰磁碟。")]
	const i64 FlushEveryChars = 64 * 1024;

	public static partial ToolSpillStream? Open(SvcSpill Spill, str SessId, out str? Err) {
		Err = null;
		if (str.IsNullOrWhiteSpace(SessId)
			|| SessId is "." or ".."
			|| SessId.IndexOfAny(['/', '\\', ':']) >= 0) {
			Err = "Session id is not valid for a spill path.";
			return null;
		}
		var Root = Spill.SessionsRoot;
		if (str.IsNullOrWhiteSpace(Root)) {
			Err = "Application base directory is not available; cannot write the spill file.";
			return null;
		}
		try {
			var Dir = System.IO.Path.Combine(Root, SessId, "spill");
			Directory.CreateDirectory(Dir);
			var FilePath = System.IO.Path.GetFullPath(
				System.IO.Path.Combine(Dir, $"{Pryts.Core.Session.SessEvMk.NewId()}.txt")
			);
			var Fs = new FileStream(
				FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read
				,8192, FileOptions.Asynchronous
			);
			var R = new ToolSpillStream {
				Path = FilePath,
				Writer = new StreamWriter(Fs, new UTF8Encoding(false)) { AutoFlush = false },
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
