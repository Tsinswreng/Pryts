namespace Pryts.Test.Agent.Mcp;

using Tsinswreng.CsTreeTest;

[Doc("""
MCP 的測試類主檔: 只取被測對象、串起各分片。

*全部離線*: 客戶端連的是本機用 bash 起的小假伺服器, 不連外網、不裝任何東西。
""")]
public partial class TestMcpTools : Tester{
	[Doc("掛上各分片。")]
	public override void Init(){
		RegisterClient();
		RegisterHost();
		RegisterMcpCfgSrc();
		RegisterLocalClientBoot();
	}
}
