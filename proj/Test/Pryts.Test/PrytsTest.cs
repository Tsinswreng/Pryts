using Pryts.Test.Agent.Tools;
using Pryts.Test.Domains.Calculator;
using Pryts.Test.Agent.Llm;
using Pryts.Test.Ui;
using Pryts.Test.Ui.Chat;
using Pryts.Test.Agent.Web;
using Pryts.Test.Agent.Mcp;
using Pryts.Test.Agent.Skills;
using Pryts.Test.Client;
using Pryts.Test.Agent.Engine;
using Pryts.Test.Agent.Session;
using Pryts.Test.Agent.Acp;
using Pryts.Test.Server;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test;

[Doc($$"""
本程序集對外的入口：只產出測試樹，不執行測試。

執行入口在 `{{nameof(Program)}}`。
""")]
public static class PrytsTest{
	[Doc("""
	建出本程序集的整棵測試樹。

	#Rtn[測試樹的根節點；只建樹，不跑用例]
	""")]
	public static ITestNode MkTree(){
		var Tester = new PrytsTester();
		// 根節點名取程序集名，被上層收編時才不會與上層的根重名。
		Tester.TestNode = new TestNode{
			UniqName = "Pryts.Test",
		};
		// 先把各測試類掛完，再標記已初始化。
		Tester.Init();
		// 根節點由本方法手工建立，框架不會代為設置這個旗標。
		Tester.Inited = true;
		return Tester.TestNode;
	}
}

[Doc("""
本程序集的組裝器：只掛測試類，不寫用例。

一個被測類配一個測試類，用例寫在各自的測試類裏。
""")]
public class PrytsTester : Tester{
	[Doc("""
	把本程序集要跑的各測試類掛到根節點下。
	""")]
	public override void Init(){
		// AddTester 是 ITester 的擴展方法，故顯式用 this 作接收者。
		this.AddTester<TestCalculator>();
		this.AddTester<TestTools>();
		// 模型接入層的用例；測試類自己建假的 HTTP 處理器，不碰真網路。
		this.AddTester<TestLlmOpenAi>();
		this.AddTester<TestUi>();
		this.AddTester<TestVmChat>();
		this.AddTester<TestWebTools>();
		this.AddTester<TestMcpTools>();
		// 技能根目錄的向上搜尋與快取；整棵子樹不並行（環境變數是行程層級的）。
		this.AddTester<TestSkillRoots>();
		// 模型清單的解析(容錯為主)。
		this.AddTester<TestModelsCfg>();
		this.AddTester<TestHeadless>();
		// 循環與會話引擎的用例；每個用例自建臨時目錄與假模型，不共用狀態。
		this.AddTester<TestAgentEngine>();
		// 會話改寫(截斷/刪輪)的存儲層與引擎層用例。
		this.AddTester<TestRewind>();
		// ACP 協議端：編解碼、行讀取、事件投影與整條連線的端到端用例。
		this.AddTester<TestAcpCodec>();
		this.AddTester<TestAcpLineReader>();
		this.AddTester<TestAcpEvProjector>();
		this.AddTester<TestAcpToolKinds>();
		this.AddTester<TestAcpPermPolicy>();
		this.AddTester<TestAcpStopReason>();
		this.AddTester<TestAcpPromptContent>();
		this.AddTester<TestAcpServer>();
	}
}
