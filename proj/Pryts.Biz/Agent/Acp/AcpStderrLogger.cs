namespace Pryts.Biz.Agent.Acp;

using Microsoft.Extensions.Logging;
using Tsinswreng.CsCore;

[Doc("""
只寫 stderr 的日誌器。

*為何不能用 `MkrLogger.Console`*: 那個實現寫 stdout, 而本行程的 stdout 是協議通道;
一行日誌就會讓客戶端解析失敗。stdout 純淨不是「盡量」而是硬性要求。
*為何自己寫而不配 Console provider*: 一個獨立的小類別就夠, 也不必管
`LoggerFactory` 的生命週期與 provider 設定。
*範圍*: 只實作 `ILogger` 需要的最小面; 結構化 scope 一律回 null, 本端不需要。
""")]
public partial class AcpStderrLogger : ILogger {
	[Doc("分類名; 寫在每行前面, 方便分辨是哪一塊在說話。")]
	public str Category { get; set; }

	[Doc("序列化寫入的鎖; 多個執行緒同時寫 stderr 會把行交錯。")]
	static readonly Lock WriteLock = new();

	[Doc("""
	建一個寫 stderr 的日誌器。

	#Prm[Category][分類名]
	""")]
	public partial AcpStderrLogger(str Category);

	[Doc("""
	#See[{{nameof(ILogger.BeginScope)}}]
	""")]
	public partial IDisposable? BeginScope<TState>(TState State) where TState : notnull;

	[Doc("""
	#See[{{nameof(ILogger.IsEnabled)}}]
	""")]
	public partial bool IsEnabled(LogLevel LogLevel);

	[Doc("""
	#See[{{nameof(ILogger.Log)}}]
	""")]
	public partial void Log<TState>(
		LogLevel LogLevel
		, EventId EventId
		, TState State
		, Exception? Exception
		, Func<TState, Exception?, str> Formatter
	);
}
