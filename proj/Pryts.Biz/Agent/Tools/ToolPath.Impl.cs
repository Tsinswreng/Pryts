namespace Pryts.Biz.Agent.Tools;

// 實現文件：只放 ToolPath 的函數實現，聲明見 ToolPath.cs。
public static partial class ToolPath {
	public static partial bool TryResolve(str Path, str Cwd, out str Full, out str? Err) {
		Full = "";
		Err = null;

		if (string.IsNullOrWhiteSpace(Path)) {
			Err = "Argument `path` must not be empty.";
			return false;
		}

		try {
			// 相對路徑以會話工作目錄為基準；絕對路徑則原樣正規化（去掉 .. 與重複分隔符）。
			Full = System.IO.Path.GetFullPath(Path, Cwd);
			return true;
		} catch (Exception ex) when (
			ex is ArgumentException
			or NotSupportedException
			or PathTooLongException
		) {
			Err = $"Invalid path `{Path}`: {ex.Message}";
			return false;
		}
	}

	public static partial bool TryResolveInCwd(str Path, str Cwd, out str Full, out str? Err) {
		Full = "";
		if (!TryResolve(Path, Cwd, out Full, out Err)) {
			return false;
		}

		if (string.IsNullOrWhiteSpace(Cwd)) {
			Full = "";
			Err = "Session working directory is empty; refusing a file operation without a working directory.";
			return false;
		}

		str Root;
		try {
			Root = System.IO.Path.TrimEndingDirectorySeparator(
				System.IO.Path.GetFullPath(Cwd)
			);
		} catch (Exception ex) when (
			ex is ArgumentException
			or NotSupportedException
			or PathTooLongException
		) {
			Full = "";
			Err = $"Invalid session working directory `{Cwd}`: {ex.Message}";
			return false;
		}

		var FullNorm = System.IO.Path.TrimEndingDirectorySeparator(Full);
		var Comparison = OperatingSystem.IsWindows()
			? StringComparison.OrdinalIgnoreCase
			: StringComparison.Ordinal;

		// 1: 就是工作目錄本身：放行。
		if (string.Equals(FullNorm, Root, Comparison)) {
			return true;
		}

		// 2: 必須以「工作目錄＋分隔符」開頭；只比前綴字串會讓 `repo2` 被 `repo` 誤放行。
		var Sep = System.IO.Path.DirectorySeparatorChar;
		var Prefix = Root.EndsWith(Sep) ? Root : Root + Sep;
		if (FullNorm.StartsWith(Prefix, Comparison)) {
			return true;
		}

		Full = "";
		Err = $"Path `{Path}` is outside the session working directory ({Root}). "
			+ "File operations are restricted to the working directory.";
		return false;
	}
}
