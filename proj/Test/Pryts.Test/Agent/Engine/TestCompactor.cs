using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 本文件只測 SvcCompactor；聲明在本檔，實現在 TestCompactor.Impl.cs。
public partial class TestAgentEngine {
	public partial void RegisterCompactor();

	[Doc("未超過閾值時不壓縮：不呼叫模型、不追加 Compact 事件。")]
	public partial Task<nil> Compact_BelowThreshold_DoesNothing(obj? O);

	[Doc("超過閾值時生成摘要並追加 Compact，之後的歷史由摘要重建。")]
	public partial Task<nil> Compact_AboveThreshold_ReplacesHistory(obj? O);

	[Doc("摘要為空時不追加事件：空摘要等於把歷史刪掉，寧可不壓。")]
	public partial Task<nil> Compact_EmptySummary_Skipped(obj? O);

	[Doc("配置了 CompactPrompt 時，摘要請求用它當系統提示，而不是內建那份。")]
	public partial Task<nil> Compact_UsesConfiguredPrompt(obj? O);
}
