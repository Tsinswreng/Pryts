namespace Pryts.Biz.Agent;

using System.Text;
using Pryts.Core.Infra;

// 實現文件：只放 SvcSpill 的函數實現，聲明見 SvcSpill.cs。
public partial class SvcSpill {
	public partial SvcSpill(I_GetBaseDir? BaseDir) {
		this.BaseDir = BaseDir;
	}

	public partial async Task<SpillResult> SpillAsync(str SessId, str Content, CT Ct) {
		// 1: 會話 id 是路徑片段，先擋掉分隔符；否則 `../` 會把檔案寫到 sessions 之外。
		if (str.IsNullOrWhiteSpace(SessId)
			|| SessId is "." or ".."
			|| SessId.IndexOfAny(['/', '\\', ':']) >= 0) {
			return new SpillResult {
				Ok = false,
				Error = "Session id is not valid for a spill path.",
			};
		}

		Content ??= "";
		var Root = SessionsRoot;
		if (str.IsNullOrWhiteSpace(Root)) {
			return new SpillResult {
				Ok = false,
				Error = "Application base directory is not available; cannot write the spill file.",
			};
		}

		try {
			var Dir = System.IO.Path.Combine(Root, SessId, "spill");
			Directory.CreateDirectory(Dir);

			// 2: ULID 單調可排序，檔名不會互撞；後綴固定 .txt，read 工具能直接讀。
			var FilePath = System.IO.Path.GetFullPath(
				System.IO.Path.Combine(
					Dir
					,$"{Pryts.Core.Session.SessEvMk.NewId()}.txt"
				)
			);
			await File.WriteAllTextAsync(
				FilePath
				,Content
				,new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
				,Ct
			);

			return new SpillResult {
				Ok = true,
				Path = FilePath,
				SizeBytes = Encoding.UTF8.GetByteCount(Content),
				CharCount = Content.Length,
			};
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
			or ArgumentException
			or NotSupportedException
		) {
			return new SpillResult {
				Ok = false,
				Error = ex.Message,
			};
		}
	}

	public static partial str MkNotice(SpillResult R) {
		return $"[已截斷] 全文共 {R.CharCount} 字元，完整內容見 {R.Path}（可用 read 工具讀取）";
	}
}
