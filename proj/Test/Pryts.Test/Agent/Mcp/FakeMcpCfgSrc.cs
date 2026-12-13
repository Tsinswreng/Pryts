namespace Pryts.Test.Agent.Mcp;

using Pryts.Biz.Agent.Mcp;
using Tsinswreng.CsCore;

[Doc("""
記憶體中的 MCP 伺服器清單。

*為何要有它*: `IMcpCfgSrc` 由宿主實現; 測試只需要一份可增刪的清單,
不必為此碰配置檔。
""")]
public class FakeMcpCfgSrc : IMcpCfgSrc{
	[Doc("當前的伺服器清單。")]
	public IList<McpServerCfg> Servers {get;set;} = [];
}
