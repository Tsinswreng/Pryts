namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

[Doc($$"""
{{nameof(Pryts.Core.Agent.SvcTitleGen)}} 的用例（審查測-2）。

*覆蓋面*: 首輪生成、二輪跳過（早停路徑）、空標題、模型報錯回 null、已有標題跳過、
會話級模型（審查需-7 的回歸護欄）。
用 FakeLlm 當模型、真的臨時存儲寫事件——不碰網路。
""")
]
public partial class TestTitleGen : Tester{
	public override void Init(){
		RegisterGenTitle();
	}
}
