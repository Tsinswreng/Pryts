namespace Pryts.Biz.Agent.Tools;

// 實現文件：只放 FileWalk 的函數實現，聲明見 FileWalk.cs。
public static partial class FileWalk {
	[Doc("遍歷時跳過的目錄名；比較時不分大小寫（Windows 檔案系統本身就不分）。")]
	static readonly HashSet<str> SkippedDirs = new(StringComparer.OrdinalIgnoreCase) {
		"bin",
		"obj",
		".git",
	};

	public static partial IEnumerable<WalkFile> Enumerate(str Root) {
		// 用顯式棧而不是遞歸：倉庫目錄可能很深，遞歸會吃爆呼叫棧。
		var Stack = new Stack<str>();
		Stack.Push(Root);

		while (Stack.Count > 0) {
			var Dir = Stack.Pop();

			// 1: 本層檔案。整層取不到（權限、競態刪除）就跳過本層，不讓一個目錄毀掉整個遍歷。
			str[] Files;
			try {
				Files = Directory.GetFiles(Dir);
			} catch (Exception ex) when (
				ex is UnauthorizedAccessException
				or IOException
				or System.Security.SecurityException
			) {
				continue;
			}
			foreach (var Full in Files) {
				yield return new WalkFile {
					Full = Full,
					Rel = RelPath(Root, Full),
				};
			}

			// 2: 子目錄入棧。跳過產物目錄與符號連結，後者是為了避免目錄環造成無限遍歷。
			str[] Dirs;
			try {
				Dirs = Directory.GetDirectories(Dir);
			} catch (Exception ex) when (
				ex is UnauthorizedAccessException
				or IOException
				or System.Security.SecurityException
			) {
				continue;
			}
			foreach (var Sub in Dirs) {
				var Name = System.IO.Path.GetFileName(Sub);
				if (IsSkippedDir(Name)) {
					continue;
				}
				if (IsReparsePoint(Sub)) {
					continue;
				}
				Stack.Push(Sub);
			}
		}
	}

	public static partial bool IsSkippedDir(str Name) {
		return SkippedDirs.Contains(Name);
	}

	[Doc("判斷目錄是否為符號連結；取屬性失敗時當作是，寧可少走也不冒死循環的風險。")]
	static bool IsReparsePoint(str Dir) {
		try {
			return (File.GetAttributes(Dir) & FileAttributes.ReparsePoint) != 0;
		} catch (Exception ex) when (
			ex is UnauthorizedAccessException
			or IOException
		) {
			return true;
		}
	}

	[Doc("算相對路徑並把分隔符統一成 `/`，讓 glob 與輸出跨平臺一致。")]
	static str RelPath(str Root, str Full) {
		return System.IO.Path.GetRelativePath(Root, Full).Replace('\\', '/');
	}
}
