//實現: 聲明見 SpillLinePump.cs。
namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using Pryts.Core;

public sealed partial class SpillLinePump{
	public static partial SpillLinePump? TryOpen(SvcSpill? Spill, str SessId, str Label){
		// 1: 沒有落檔服務(測試或宿主未接存儲)不是錯: 輸出照收, 只是不落檔。
		if(Spill is null){
			return null;
		}

		// 2: 開串流寫入器。路徑策略走 SvcSpillExtn, 與 SpillAsync 同一個出處。
		var Stream = ToolSpillStream.Open(Spill, SessId, out var Err);
		if(Stream is null){
			AppLog.Warn($"Failed to open spill file for `{Label}`: {Err}");
			return null;
		}

		// 3: 無界佇列 + 單讀者。AllowSynchronousContinuations=false 讓寫入端的
		//    續體不會在輸出泵的執行緒上執行, 避免磁碟慢時反壓給管道讀取。
		var Queue = System.Threading.Channels.Channel.CreateUnbounded<str>(
			new System.Threading.Channels.UnboundedChannelOptions{
				SingleReader = true,
				SingleWriter = false,
				AllowSynchronousContinuations = false,
			}
		);
		var Pump = new SpillLinePump{
			Path = Stream.Path,
			Stream = Stream,
			Queue = Queue,
		};
		// 4: 背景工作即刻開跑; 此後 Write 只是入隊。
		Pump.Worker = Task.Run(() => DrainAsync(Stream, Queue, Label));
		return Pump;
	}

	public partial void Write(str Line){
		// 泵未開啟時為空操作; TryWrite 對無界佇列恆成功, 不檢查返回值。
		Queue?.Writer.TryWrite(Line);
	}

	public partial async Task<SvcSpill.SpillResult> FinishAsync(bool Keep, CT Ct){
		// 1: 先關閘門: 之後到達的輸出不再進檔(呼叫方收尾後也不該再有)。
		Queue.Writer.TryComplete();
		// 2: 等背景工作把佇列喝完。寫入被磁碟卡住時給 15 秒上限,
		//    與背景任務收尾的既有等待一致; 逾時就帶著已寫的部分往下走。
		try{
			await Worker.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken.None);
		}catch(Exception Ex) when(Ex is TimeoutException or OperationCanceledException){
			AppLog.Warn($"Spill writer for `{Path}` did not finish cleanly: {Ex.Message}");
		}
		// 3: 由 ToolSpillStream 決定保留(拿最終路徑與大小)或刪除。
		var R = await Stream!.FinishAsync(Keep, Ct);
		Stream = null;
		return R;
	}

	[Doc("背景寫入工作: 順序消費佇列直到關閉; IO 例外只記警告, 不讓輸出端崩。")]
	static async Task DrainAsync(
		ToolSpillStream Stream
		,System.Threading.Channels.Channel<str> Queue
		,str Label
	){
		try{
			await foreach(var Line in Queue.Reader.ReadAllAsync()){
				await Stream.WriteLineAsync(Line, CancellationToken.None);
			}
		}catch(Exception Ex) when(Ex is IOException or OperationCanceledException){
			// 磁碟滿或被獨佔時, 剩餘行放棄; 呼叫方的截斷提示仍會指向這個檔(內容可能不完整)。
			AppLog.Warn($"Spill writer for `{Label}` stopped: {Ex.Message}");
		}
	}
}
