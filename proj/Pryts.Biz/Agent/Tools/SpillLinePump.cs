namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using Tsinswreng.CsCore;

[Doc($$"""
逐行邊收邊寫的 spill 泵: 輸出回調只入隊, 磁碟 IO 全在背景工作裏。

*為何需要*: 前臺與背景 bash 的完整輸出原先先積在記憶體(`Full` 緩衝),
截斷時再一次寫檔——輸出數百 MB 的命令會把記憶體吃光。改成本類之後,
每一行在到達的同時就流向 spill 檔, 記憶體佔用與輸出總量無關。

*為何要佇列而不是回調裏直接寫*: stdout/stderr 兩個泵在執行緒池上並行進來,
直接寫同一個 {{nameof(System.IO.StreamWriter)}} 會交錯; 而且輸出回調裏做磁碟 IO
會把管道讀取堵住(磁碟慢時背壓傳導給子進程, 輸出秩序不可控)。
無界佇列在此可接受: 消費端唯一的工作是順序寫檔, 速率遠高於產生端。

*未截斷也開檔*: 何時截斷事先不知道, spill 檔只能先開着;
結束時沒截斷就把檔案刪掉({{nameof(FinishAsync)}} 的 Keep=false),
與背景任務的既有語義一致。
""")]
public sealed partial class SpillLinePump{
	[Doc("已規劃的 spill 檔絕對路徑; 開啟失敗時為空串。")]
	public str Path {get; private set;} = "";

	[Doc("底層串流寫入器; 由背景工作獨佔, 未開啟或已收尾時為 null。")]
	ToolSpillStream? Stream;

	[Doc("輸出行的佇列; 兩個輸出泵並行寫、單個背景工作順序消費。")]
	System.Threading.Channels.Channel<str> Queue = null!;

	[Doc("背景寫入工作; 收尾時要等它把佇列喝完。")]
	Task Worker = Task.CompletedTask;

	[Doc($$"""
	開一個泵。
	#Prm[{{nameof(Spill)}}][落檔服務; null 時直接回 null(呼叫方照常運行, 只是不落檔)。]
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(Label)}}][日誌裏辨認這個泵的標籤(任務 id 或工具名)。]
	#Rtn[可用的泵; 開啟失敗時回 null 並記警告——輸出照收, 只是截斷時無檔可指。]
	""")]
	public static partial SpillLinePump? TryOpen(SvcSpill? Spill, str SessId, str Label);

	[Doc("追加一行(不含換行); 非阻塞, 只入隊。泵未開啟時是空操作。")]
	public partial void Write(str Line);

	[Doc($$"""
	收尾: 等佇列消費完、flush、按 Keep 決定保留或刪除檔案。
	#Prm[{{nameof(Keep)}}][真=保留檔案並回成功結果; 假=刪除檔案。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[落檔結果; Keep=false 時 Ok=false 且 Error="not truncated"(與既有語義一致)。]
	""")]
	public partial Task<SvcSpill.SpillResult> FinishAsync(bool Keep, CT Ct);
}
