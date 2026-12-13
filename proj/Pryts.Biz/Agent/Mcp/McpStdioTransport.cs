namespace Pryts.Biz.Agent.Mcp;

using System.Diagnostics;
using Tsinswreng.CsCore;

[Doc("""
以 stdio 連上一個 MCP 伺服器的傳輸層。

*一行一條 JSON*: MCP 的 stdio 傳輸用換行分幀; 本層只負責起子進程、
寫一行、讀一行, 不認識 JSON-RPC 的語義。

*stderr 一定要讀*: 子進程的 stderr 若沒人讀, 緩衝區滿了會把子進程卡死;
故這裡持續讀並保留最後幾行, 啟動失敗時附在錯誤訊息裡, 排查比一句
「啟動失敗」有用得多。

*生命週期*: 釋放時先關 stdin, 再殺整棵進程樹——只殺父進程會留下孤兒孫進程。
""")]
public partial class McpStdioTransport : IAsyncDisposable{
	[Doc("啟動配置; 命令、參數、工作目錄、環境變數都從這裡取。")]
	public McpServerCfg Cfg {get;set;}

	[Doc("逾時與保留行數等策略。")]
	public OptMcp Opt {get;set;}

	[Doc("子進程; 尚未啟動或已釋放時為 null。")]
	public Process? Proc {get;private set;}

	[Doc("子進程 id; 未啟動時為 null。測試靠它確認進程真的被回收。")]
	public i32? Pid => Proc?.Id;

	[Doc("子進程 stderr 的最後幾行; 只保留 `OptMcp.StderrTailLines` 行。")]
	public IList<str> StderrLines {get;} = [];

	[Doc("把 stderr 尾巴接成一個字串; 啟動失敗時用。")]
	public str StderrTail => string.Join('\n', StderrLines);

	[Doc($$"""
	建立傳輸器(尚未啟動)。
	#Prm[{{nameof(Cfg)}}][啟動配置。]
	#Prm[{{nameof(Opt)}}][策略選項。]
	""")]
	public partial McpStdioTransport(McpServerCfg Cfg, OptMcp Opt);

	[Doc($$"""
	起子進程並接上三條管道。
	#Prm[{{nameof(Ct)}}][取消; 取消時會嘗試回收子進程。]
	#Throw[{{nameof(McpErr)}}][命令不存在、沒有執行權限等啟動失敗時。]
	""")]
	public partial Task StartAsync(CT Ct);

	[Doc($$"""
	讀一行; 子進程關閉輸出時回 null。
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[去掉行尾換行的一行; 串流結束時為 null。]
	""")]
	public partial Task<str?> ReadLineAsync(CT Ct);

	[Doc($$"""
	寫一行並補上換行。
	#Prm[{{nameof(Line)}}][單行 JSON。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Throw[{{nameof(McpErr)}}][管道已關閉或寫入失敗時。]
	""")]
	public partial Task WriteLineAsync(str Line, CT Ct);

	[Doc("關閉 stdin 並回收整棵進程樹。重複呼叫無害。")]
	public partial ValueTask DisposeAsync();

	[Doc("收到一行 stderr; 只保留最後幾行。")]
	private partial void OnStderr(str? Line);
}
