using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

[Doc("""
引擎的測試類主檔：只把各分片掛起來，不寫用例。

分片與被測對象一一對應:
- TestSessionStore       對應 SvcSessionStore
- TestPromptBuilder      對應 SvcPromptBuilder
- TestAgentLoop          對應 SvcAgent
- TestCompactor          對應 SvcCompactor

*每個用例自建 EngineEnv*: 引擎會寫檔、會跑串流，共用一套裝配等於讓用例互相污染；
臨時目錄由 EngineEnv 在 Dispose 時刪掉。
""")]
public partial class TestAgentEngine : Tester {
	public override void Init() {
		RegisterSessionStore();
		RegisterPromptBuilder();
		RegisterAgentLoop();
		RegisterCompactor();
		RegisterFork();
		RegisterSystemPromptEv();
		RegisterSummaryRender();
	}
}
