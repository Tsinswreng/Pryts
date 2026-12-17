namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

[Doc($$"""
引擎行爲新增面的用例: 串流可重試失敗的整步重試（審查功-1）、
工作目錄切換與 CfgChange 事件（審查需-2）、定位最後一條用戶訊息（審查耦-3）、
在跑輪查詢（審查效-5）、圖片能力回絕（審查需-1 引擎側）、工具並行上限走配置（審查需-5）。
""")
]
public partial class TestEngineRetry : Tester{
	public override void Init(){
		RegisterRetry();
		RegisterCfgAndQuery();
	}
}
