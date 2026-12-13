namespace Pryts.Test.Agent.Acp;

using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(Pryts.Biz.Agent.Acp.AcpCodec)}}` 的測試類主檔: 只串起各分片, 不寫用例。

一個被測函數配一個分片文件; 用例名與函數名同名, 回報時一眼看得出測的是哪個函數。
""")]
public partial class TestAcpCodec : Tester {
	[Doc("""
	掛上各分片。
	""")]
	public override void Init() {
		RegisterParse();
		RegisterMkMessage();
	}
}
