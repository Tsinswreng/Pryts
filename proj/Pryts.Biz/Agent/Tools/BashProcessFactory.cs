namespace Pryts.Biz.Agent.Tools;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Tsinswreng.CsCore;

[Doc($$"""
bash 子進程的共用組裝與終結。

*為何收斂*: 前臺({{nameof(BashTool)}})與背景({{nameof(SvcJobs)}})原先各寫一份
`ProcessStartInfo` 組裝與進程樹終結, 兩份只差 `EnableRaisingEvents` 一項。
任何一處要改編碼、加環境變數時都得記得改兩處, 漏一處就是前後臺行爲漂移。

*編碼策略*: 子進程輸出一律按 UTF-8 解。不設的話 .NET 用主控臺碼頁
(中文 Windows 上是 936), 而 Git Bash 吐的是 UTF-8, 中文在工具結果裏會變亂碼。
BOM 由讀取端的解碼器自己吞掉, 故兩個 Encoding 都用不發射 BOM 的執行個體。
""")]
public static partial class BashProcessFactory{
	[Doc($$"""
	組一次 bash 命令的啟動資訊。
	#Prm[{{nameof(BashPath)}}][bash 可執行檔路徑。]
	#Prm[{{nameof(Cwd)}}][工作目錄; 命令在其中執行。]
	#Prm[{{nameof(Command)}}][要交給 `bash -c` 的命令全文。]
	#Rtn[未啟動的啟動資訊; 呼叫方按需再補旗標(如 {{nameof(Process.EnableRaisingEvents)}})。]
	""")]
	public static partial ProcessStartInfo MkStartInfo(str BashPath, str Cwd, str Command);

	[Doc($$"""
	殺掉整棵進程樹。
	*為何整樹*: 只殺 bash 本身時, 它啓動的孫進程(例如管線裏的 `sleep`)會殘留,
	繼續持有管道與檔案控制代碼。
	#Prm[{{nameof(Proc)}}][要終結的進程。]
	#Rtn[確實發出了 Kill 為真; 進程已結束或平臺不支援時為假(非錯誤)。]
	""")]
	public static partial bool TryKillTree(Process Proc);
}
