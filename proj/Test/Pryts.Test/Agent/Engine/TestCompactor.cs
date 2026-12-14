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

	[Doc("輸入超長時保留開頭（先前摘要）與結尾，只砍中段。")]
	public partial Task<nil> Compact_ClipKeepsPriorSummaryAndTail(obj? O);

	[Doc("每條工具結果都先壓成頭尾短版，避免大量檔案內容吃掉摘要預算。")]
	public partial Task<nil> Compact_SlimsToolContent(obj? O);

	[Doc("壓縮輸入要回新清單，不得就地改呼叫方給的訊息。")]
	public partial Task<nil> Compact_SlimDoesNotMutateInput(obj? O);
}
