namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
一個 MCP 伺服器的啟動配置。

*為何是資料而不是工具聲明*: 這是部署配置(使用者自己填的伺服器清單),
不是模型看得到的參數; 清單由宿主經 {{nameof(IMcpCfgSrc)}} 注入。
""")]
public class McpServerCfg{
	[Doc("伺服器名; 用來加工具名前綴, 必須在清單內唯一。")]
	public str Name {get;set;} = "";

	[Doc("啟動命令; 例如 `npx`、`dotnet` 或某個可執行檔的絕對路徑。")]
	public str Command {get;set;} = "";

	[Doc("命令列參數; 逐項傳遞, 不經過 shell 解析。")]
	public IList<str> Args {get;set;} = [];

	[Doc("子進程的工作目錄; null 或空白表示繼承當前進程。")]
	public str? Cwd {get;set;}

	[Doc("額外的環境變數; 其餘變數繼承當前進程。")]
	public IDictionary<str, str> Env {get;set;} = new Dictionary<str, str>();
}
