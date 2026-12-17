using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本分片：投影器的去重與滾動窗口（效-8 的正確性面）。
public partial class TestChatEvProjector {
	public partial void RegisterDedup();

	///同一條事件（同 id）由兩條來源送，只套用一次。
	public partial Task<nil> Dedup_SameIdAppliedOnce(obj? O);

	///不同 id 的事件互不影響。
	public partial Task<nil> Dedup_DistinctIdsAllApplied(obj? O);

	public partial void RegisterSeenWindow();

	///未達窗口上限時，回放收縮（CompactSeen）不清掉任何近條 id。
	public partial Task<nil> SeenWindow_BelowLimitKept(obj? O);

	///超過窗口上限後，最舊的 id 被收縮掉——再次送達會被當新事件套用（設計取捨：滾動窗口只保證近期去重）。
	public partial Task<nil> SeenWindow_OldestEvictedAfterLimit(obj? O);
}
