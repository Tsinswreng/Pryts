namespace Pryts.Test.Agent.Mcp;

using Pryts.Biz.Agent.Mcp;
using Tsinswreng.CsCore;

[Doc("""
本機的小假 MCP 伺服器: 把一段 bash 腳本寫到臨時目錄, 再用本機的 bash 起它。

*為何用 bash 而不是 dotnet*: 專案已約定本機一定有 bash; 起一個 shell 比為測試再編一個
程式快得多, 而且腳本讀寫的是純文字, 一眼看得出協議內容。

*生命週期*: 每個實例一個臨時目錄, 釋放時整個刪掉。
""")]
public partial class FakeMcpServer : IAsyncDisposable{
	[Doc("臨時目錄; 釋放時整個刪除。")]
	public str Dir {get;}

	[Doc("腳本檔的絕對路徑。")]
	public str ScriptPath {get;}

	[Doc("可直接交給客戶端的伺服器配置; 命令是本機 bash。")]
	public McpServerCfg Cfg {get;}

	[Doc($$"""
	把腳本寫進臨時目錄並造出配置(不啟動)。
	#Prm[{{nameof(Name)}}][伺服器名; 決定工具名前綴。]
	""")]
	public partial FakeMcpServer(str Name);

	[Doc("刪除臨時目錄; 重複呼叫無害。")]
	public partial ValueTask DisposeAsync();

	[Doc("找本機的 bash; 找不到時拋出含安裝說明的錯誤。")]
	public static partial str BashPath();
}
