namespace Pryts.Biz.Agent.Tools;

// 實現文件：只放 BashLocator 的函數實現，聲明見 BashLocator.cs。
public static partial class BashLocator {
	public static partial bool TryFind(out str BashPath, out str? Err) {
		BashPath = "bash";
		Err = null;

		if (!OperatingSystem.IsWindows()) {
			return true;
		}

		// 1: 逐個 PATH 目錄找 bash.exe。PATH 條目可能帶引號或空白，先清掉。
		var PathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
		foreach (var Raw in PathVar.Split(System.IO.Path.PathSeparator)) {
			var Dir = Raw.Trim().Trim('"');
			if (Dir.Length == 0) {
				continue;
			}
			try {
				var Candidate = System.IO.Path.Combine(Dir, "bash.exe");
				if (File.Exists(Candidate)) {
					BashPath = Candidate;
					return true;
				}
			} catch (ArgumentException) {
				// PATH 裏的畸形條目直接跳過，不影響其他目錄的查找。
			}
		}

		// 2: 找不到時給出「裝甚麼、怎麼掛 PATH」的說明，而不是一句 not found。
		Err = "bash.exe was not found on PATH. On Windows, install Git for Windows "
			+ "(it ships bash.exe under `Git\\bin`) and add that directory to PATH, then retry. "
			+ "WSL's `bash.exe` alone is not sufficient because it does not run in the session working directory.";
		return false;
	}
}
