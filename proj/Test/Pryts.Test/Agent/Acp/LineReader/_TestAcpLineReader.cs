namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
`{{nameof(AcpLineReader)}}` 的測試類主檔。

*為何值得單獨測*: 它是整個協議的入口——分批到達、超長行、EOF 少一個換行
這三件事只要有一件做錯, 症狀會是「客戶端偶爾卡住」這種最難查的問題。
""")]
public partial class TestAcpLineReader : Tester {
	[Doc("掛上 `{{nameof(AcpLineReader.ReadAsync)}}` 的用例。")]
	public override void Init() {
		RegisterReadAsync();
	}
}
