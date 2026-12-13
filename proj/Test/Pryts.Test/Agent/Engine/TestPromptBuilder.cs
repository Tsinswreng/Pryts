using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 本文件只測 SvcPromptBuilder；聲明在本檔，實現在 TestPromptBuilder.Impl.cs。
public partial class TestAgentEngine {
	public partial void RegisterPromptBuilder();

	[Doc("系統提示五段齊全：基礎指令、環境事實、說明檔、工具清單、技能清單。")]
	public partial Task<nil> Prompt_System_HasFiveSections(obj? O);

	[Doc("說明檔由遠及近注入：上層目錄的 AGENTS.md 排在工作目錄的之前。")]
	public partial Task<nil> Prompt_AgentDocs_FarToNear(obj? O);

	[Doc("技能清單只取 YAML 頭的名稱與描述，不帶正文。")]
	public partial Task<nil> Prompt_Skills_NameAndDescriptionOnly(obj? O);

	[Doc("歷史投影：User／Assistant（含 ToolCalls）／Tool 三種角色與順序都正確。")]
	public partial Task<nil> Prompt_History_Projection(obj? O);

	[Doc("Compact 之後，更早的歷史被摘要取代，只留摘要與其後的事件。")]
	public partial Task<nil> Prompt_History_CompactedReplaced(obj? O);

	[Doc("會話級系統提示覆寫只換掉「基礎指令」，環境事實／說明檔／工具／技能照常。")]
	public partial Task<nil> Prompt_SystemPrompt_OverridesBaseOnly(obj? O);
}
