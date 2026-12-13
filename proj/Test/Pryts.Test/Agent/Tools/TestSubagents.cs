namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測子智能體系列工具（subagent／list_agents／interrupt_agent／ask_user），
且只有聲明；實現見 `TestSubagents.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterSubagents();

	[Doc("派子要建立帶 ParentId 的子會話、發提示，並把子的最終回覆回填。")]
	public partial Task<nil> Subagent_CreatesChildAndReturnsReply(obj? O);

	[Doc("達到深度上限時要拒絕，不能無限遞歸。")]
	public partial Task<nil> Subagent_DepthLimit_Rejected(obj? O);

	[Doc("只讀模式要拒絕派子。")]
	public partial Task<nil> Subagent_ReadOnly_Rejected(obj? O);

	[Doc("會話級 running 子數量到頂時要拒絕並列出目前子智能體。")]
	public partial Task<nil> Subagent_Limit_Rejected(obj? O);

	[Doc("未到上限時要放行。")]
	public partial Task<nil> Subagent_Limit_Below_Allows(obj? O);

	[Doc("上限為 0 時不限制。")]
	public partial Task<nil> Subagent_Limit_Zero_Unlimited(obj? O);

	[Doc("同一輪並行派 5 個、上限 4：只能放行 4 個，第 5 個要被拒。")]
	public partial Task<nil> Subagent_ParallelLimit_RejectsFifth(obj? O);

	[Doc("子的提示失敗要回錯，並順手終止子會話。")]
	public partial Task<nil> Subagent_Failure_ReturnsError(obj? O);

	[Doc("list_agents 只列本會話的直接子，並推導出 running 狀態。")]
	public partial Task<nil> ListAgents_FiltersChildren(obj? O);

	[Doc("interrupt_agent 要對直接子呼叫 Cancel。")]
	public partial Task<nil> InterruptAgent_CancelsChild(obj? O);

	[Doc("interrupt_agent 不得中斷非直接子。")]
	public partial Task<nil> InterruptAgent_NotChild_Rejected(obj? O);

	[Doc("宿主沒有提問能力時要回 Skipped，而不是拋。")]
	public partial Task<nil> AskUser_NullHost_Skipped(obj? O);

	[Doc("有提問能力時要回傳選中的選項。")]
	public partial Task<nil> AskUser_ReturnsAnswer(obj? O);
}
