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
}
