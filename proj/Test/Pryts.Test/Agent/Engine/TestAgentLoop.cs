using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 本文件只測 SvcAgent 的循環；聲明在本檔，實現在 TestAgentLoop.Impl.cs。
public partial class TestAgentEngine {
	public partial void RegisterAgentLoop();

	[Doc("單步回覆：模型不再要求工具，本輪以 end_turn 結束，最終 AssistantMsg 完整進日誌。")]
	public partial Task<nil> Agent_SingleStep_EndTurn(obj? O);

	[Doc("工具一輪多步：第一步要求工具、第二步收尾；歷史裡助手訊息帶 ToolCalls、工具結果正確回填。")]
	public partial Task<nil> Agent_ToolRound_MultiStep(obj? O);

	[Doc("工具失敗回填：工具回報失敗不中斷整輪，失敗以 ToolResult.IsError 進日誌。")]
	public partial Task<nil> Agent_ToolFailure_Backfilled(obj? O);

	[Doc("取消：串流中途中止，停止原因為 cancelled，已生成文字留在 Err 事件但不進模型歷史。")]
	public partial Task<nil> Agent_Cancel_MidStream(obj? O);

	[Doc("步數上限：模型一直要求工具時，到 MaxSteps 就停，日誌裡不多不少正好那麼多步。")]
	public partial Task<nil> Agent_MaxSteps_Stops(obj? O);

	[Doc("重入拒絕：同一會話已有一輪在跑時，第二次 Prompt 直接拋，不排隊、不寫事件。")]
	public partial Task<nil> Agent_Reentrancy_Rejected(obj? O);

	[Doc("權限模式傳到工具：只讀模式下工具看到的 IToolCtx.Perm 是 ReadOnly。")]
	public partial Task<nil> Agent_PermMode_SeenByTool(obj? O);

	[Doc("跟隨：先回放已有事件，再收到本輪實時追加的事件，順序與日誌一致。")]
	public partial Task<nil> Agent_Follow_ReplaysThenStreams(obj? O);
}
