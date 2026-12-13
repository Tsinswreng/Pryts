namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測「系統提示寫進日誌」這件事（`ESessEvType.SystemPrompt`）。

*為何要記*: 系統提示決定模型看得到什麼（工具、說明檔、技能），事後要回答
「當時模型到底看到什麼」只能靠這條事件。
*去重語義*: 同會話內容沒變就不重複寫；真正的變更（說明檔、技能、工具）要留下新的一條。
""")]
public partial class TestAgentEngine {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterSystemPromptEv();

	[Doc("首輪要寫一條 SystemPrompt，內容等於送給模型的系統提示。")]
	public partial Task<nil> SysPrompt_RecordedOnFirstTurn(obj? O);

	[Doc("同會話第二輪內容沒變時不重複寫。")]
	public partial Task<nil> SysPrompt_NotDuplicatedOnSecondTurn(obj? O);

	[Doc("說明檔變更後要再寫一條，且內容反映變更。")]
	public partial Task<nil> SysPrompt_RecordedWhenChanged(obj? O);

	[Doc("SystemPrompt 事件不得被投影進模型歷史。")]
	public partial Task<nil> SysPrompt_NotProjectedIntoHistory(obj? O);

	[Doc("跑一輪只有一句回覆的對話；回傳會話 id。")]
	private static partial Task<str> RunOneTurn(
		Pryts.Test.Agent.Engine.EngineEnv Env, str SessId, str Text
	);
}
