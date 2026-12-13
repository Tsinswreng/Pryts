namespace Pryts.Biz.Agent.Acp;

using Microsoft.Extensions.Logging;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpStderrLogger)}} 的實現。")]
public partial class AcpStderrLogger {
	public partial AcpStderrLogger(str Category) {
		// 1: 分類名可以為空(等於不分類), 但不能是 null。
		this.Category = Category ?? "";
	}

	public partial IDisposable? BeginScope<TState>(TState State) where TState : notnull {
		// 1: 本端不需要結構化 scope; 回 null 是 ILogger 允許的「沒有 scope」。
		return null;
	}

	public partial bool IsEnabled(LogLevel LogLevel) {
		// 1: 一律記錄: 這條路徑的輸出量本來就小(正常情況下只有啟動與錯誤),
		//    而排查 ACP 問題時最需要的正是這些訊息。
		return LogLevel != LogLevel.None;
	}

	public partial void Log<TState>(
		LogLevel LogLevel
		, EventId EventId
		, TState State
		, Exception? Exception
		, Func<TState, Exception?, str> Formatter
	) {
		// 1: 先成形訊息; 格式化成例外也一併寫在自己這一行裡, 免得兩行被別的執行緒插進來。
		var Msg = Formatter(State, Exception);
		var Line = $"[{LogLevel}] {Category}: {Msg}";

		// 2: stderr 可能已關閉(宿主把所有的流都收了); 寫失敗就安靜放棄, 不能讓日誌把流程炸掉。
		try {
			lock (WriteLock) {
				Console.Error.WriteLine(Line);
			}
		} catch (Exception Ex) when (Ex is IOException or ObjectDisposedException) {
			// 3: 刻意吞掉: 日誌送不出去不是本端能處理的錯誤, 往上拋只會掩蓋真正的原因。
		}
	}
}
