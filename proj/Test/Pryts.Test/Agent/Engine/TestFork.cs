using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 本文件只測會話分叉、中繼資料更新與標題生成；聲明在本檔，實現在 TestFork.Impl.cs。
public partial class TestAgentEngine {
	public partial void RegisterFork();

	[Doc("UpdateMeta 只改 meta.json：標題變了、活動時刻與事件數都不變。")]
	public partial Task<nil> Store_UpdateMeta_ChangesTitleOnly(obj? O);

	[Doc("分叉複製前綴（含截止事件）：事件 id 與時間戳保留，ParentId 指向來源，來源不變。")]
	public partial Task<nil> Agent_Fork_CopiesPrefix(obj? O);

	[Doc("分叉會複製附件：新會話的圖片引用指向自己的目錄，讀回內容與原圖一致。")]
	public partial Task<nil> Agent_Fork_CopiesAttachments(obj? O);

	[Doc("分叉指定不存在的事件 id 時明確失敗，不建出半成品會話。")]
	public partial Task<nil> Agent_Fork_UnknownEventId_Throws(obj? O);

	[Doc("首輪正常結束後生成標題並寫回中繼資料；第二輪不再重複生成。")]
	public partial Task<nil> Agent_TitleGen_WritesTitleAfterFirstTurn(obj? O);

	[Doc("標題生成失敗不影響本輪：停止原因仍是 end_turn，標題保持空。")]
	public partial Task<nil> Agent_TitleGen_FailureDoesNotBreakTurn(obj? O);
}
