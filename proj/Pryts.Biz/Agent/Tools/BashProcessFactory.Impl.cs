//實現: 聲明見 BashProcessFactory.cs。
namespace Pryts.Biz.Agent.Tools;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;

public static partial class BashProcessFactory{
	public static partial ProcessStartInfo MkStartInfo(str BashPath, str Cwd, str Command){
		var Psi = new ProcessStartInfo{
			FileName = BashPath,
			WorkingDirectory = Cwd,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			CreateNoWindow = true,
			// 編碼理由見本類檔頭; 兩處(前臺/背景)必須一致, 故只在此建。
			StandardOutputEncoding = new UTF8Encoding(false),
			StandardErrorEncoding = new UTF8Encoding(false),
		};
		// 用 ArgumentList 逐段傳參, 不自己拼引號; 命令內含引號時不會被逃逸打穿。
		Psi.ArgumentList.Add("-c");
		Psi.ArgumentList.Add(Command);
		return Psi;
	}

	public static partial bool TryKillTree(Process Proc){
		try{
			// 已結束的進程再 Kill 會拋, 先問一次; 這裏的回 false 是「沒有可殺的」, 不是失敗。
			if(Proc.HasExited){
				return false;
			}
			Proc.Kill(entireProcessTree: true);
			return true;
		}
		// 進程剛好在我檢查與終結之間退出(InvalidOperation)、
		// 平臺不支援整樹終結(NotSupported)、或系統層拒絕(Win32)——
		// 三者都沒有可做的補救, 統一回「沒殺成」。
		catch(Exception Ex) when(
			Ex is InvalidOperationException
			or NotSupportedException
			or Win32Exception
		){
			return false;
		}
	}
}
