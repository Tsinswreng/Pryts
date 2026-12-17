namespace Pryts.Biz.Agent;

using System.Text;
using Tsinswreng.CsCore;

[Doc($$"""
文字檔的共用開檔入口。

*為何要收斂到一份*: 「共享讀＋UTF-8＋BOM 偵測＋NUL 二進位偵測」這組開檔參數
原先在 ReadFileTool、GrepTool、會話存儲(SvcSessionStore)三處各寫一份。
三份的細節已經開始漂移(緩衝大小、FileOptions 各不相同);
任何一處要改策略(例如放寬共享寫、換偵測視窗)都得記得改三處,
漏一處就是行爲不一致的隱性 bug。收斂後調用方只表達「我要讀文字」,
「怎麼開檔才安全」只有一個出處。

*共享讀的語義*: `FileShare.ReadWrite | Delete` 讓正在被寫入的檔案(日誌、
正在生成的輸出)也能讀, 讀者與寫者互不阻塞; 這是工具能讀「活檔」的前提。

*UTF-8 無 BOM 發射 + 偵測*: 讀入時尊重檔案自帶的 BOM(detectEncodingFromByteOrderMarks),
寫出時不發射 BOM(由寫入方自行決定); 兩件事互不影響。

*基礎 API 優先*: 本類只提供最小組合件(開流、造讀取器、探測 NUL),
不提供「一步到位讀整檔」的封裝——調用方的截斷/匹配策略各不相同,
組合件才不會把任何一方的策略寫死。
""")]
public static partial class TextFileOpen{
	[Doc("NUL 二進位偵測的視窗大小(位元組); 開頭含 NUL 幾乎必是二進位格式。")]
	public const i32 HeadProbeBytes = 8192;

	[Doc($$"""
	以共享讀模式開啟文字檔。
	#Prm[{{nameof(Path)}}][絕對路徑。]
	#Rtn[已開啟的檔案流; 呼叫方負責釋放。]
	#Throw[{{nameof(System.IO.IOException)}}][開檔失敗時原樣拋出, 由調用方分類。]
	""")]
	public static partial System.IO.FileStream OpenSharedRead(str Path);

	[Doc($$"""
	為共用讀模式的檔案流造文字讀取器。
	#Prm[{{nameof(Fs)}}][由 {{nameof(OpenSharedRead)}} 取得的流。]
	#Rtn[UTF-8 讀取器; 釋放時一併關閉底層流。]
	""")]
	public static partial StreamReader MkReader(System.IO.FileStream Fs);

	[Doc($$"""
	探測檔案開頭是否含 NUL 位元組(二進位偵測)。
	探測後把流位置回退到起點, 之後的讀取不受影響。
	#Prm[{{nameof(Fs)}}][由 {{nameof(OpenSharedRead)}} 取得的流。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[開頭視窗內含 NUL 為真——把它當 UTF-8 文字解只會得到替換字符, 不如明確拒讀。]
	""")]
	public static partial Task<bool> HeadHasNulAsync(System.IO.FileStream Fs, CT Ct);
}
