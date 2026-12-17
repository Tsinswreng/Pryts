//實現: 聲明見 TextFileOpen.cs。
namespace Pryts.Biz.Agent;

using System.Text;

public static partial class TextFileOpen{
	public static partial System.IO.FileStream OpenSharedRead(str Path){
		// 統一開檔參數: 共享讀(ReadWrite|Delete, 允許讀正在被寫的活檔)、
		// 異步 IO、順序掃描提示(逐行消費的存取模式, 給檔案系統一個預讀建議)。
		return new System.IO.FileStream(
			Path
			,System.IO.FileMode.Open
			,System.IO.FileAccess.Read
			,System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete
			,bufferSize: 8192
			,System.IO.FileOptions.Asynchronous | System.IO.FileOptions.SequentialScan
		);
	}

	public static partial StreamReader MkReader(System.IO.FileStream Fs){
		// encoderShouldEmitUTF8Identifier: false —— 讀取器不需要也不應該寫出 BOM;
		// detectEncodingFromByteOrderMarks: true —— 讀入時尊重檔案自帶的 BOM。
		return new StreamReader(
			Fs
			,new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
			,detectEncodingFromByteOrderMarks: true
			,bufferSize: 8192
			,leaveOpen: false
		);
	}

	public static partial async Task<bool> HeadHasNulAsync(System.IO.FileStream Fs, CT Ct){
		// 1: 只探測開頭視窗。多數二進位格式的魔數區都在前幾個位元組,
		//    掃整檔既慢也無必要——超長的純文字檔開頭乾淨就是乾淨。
		var Head = new byte[HeadProbeBytes];
		var HeadLen = await Fs.ReadAsync(Head.AsMemory(), Ct);
		// 2: 探測是「窺視」而不是「消費」: 回退位置, 讓後續讀取從頭開始。
		Fs.Position = 0;
		return Array.IndexOf(Head, (byte)0, 0, HeadLen) >= 0;
	}
}
