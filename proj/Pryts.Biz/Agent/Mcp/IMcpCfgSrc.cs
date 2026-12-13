namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
MCP 伺服器清單的來源。

*為何注入而不是硬編碼*: 伺服器清單隨部署與使用者而異(不同的機器掛不同的
MCP 伺服器); 硬編碼會讓同一份二進位只能跑一種配置。

*宿主怎麼接*: 由宿主(設定模組、測試)實現本介面; 每次取 {{nameof(Servers)}} 都回當前值,
故設定變更後重建 {{nameof(SvcMcpHost)}} 即可生效。
""")]
public interface IMcpCfgSrc{
	[Doc("當前的伺服器清單; 可以為空。")]
	IList<McpServerCfg> Servers {get;}
}
