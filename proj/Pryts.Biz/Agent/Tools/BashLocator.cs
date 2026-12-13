namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
定位 bash 可執行檔。

*為何要自己找*：Windows 上 `bash.exe` 不一定在 PATH 的前面，
也可能只裝了 WSL 的 `bash.exe` 而沒有 Git Bash；
只丟一句 `Win32Exception` 對模型毫無幫助。找到或找不到都要給得出可操作的原因。

*非 Windows*：直接用 `bash`，由作業系統從 PATH 解析。
""")]
public static partial class BashLocator {
	[Doc($$"""
	找出可用的 bash。
	#Prm[{{nameof(BashPath)}}][可執行檔路徑；非 Windows 時為 `bash`。]
	#Prm[{{nameof(Err)}}][找不到時的可操作說明；成功時為 null。]
	#Rtn[是否找到。]
	""")]
	public static partial bool TryFind(out str BashPath, out str? Err);
}
