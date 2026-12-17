using Pryts.Core.Session;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;
// 實現：去重與滾動窗口。
public partial class TestChatEvProjector {
	public partial void RegisterDedup() {
		this.AddTestCase(nameof(Dedup_SameIdAppliedOnce), Dedup_SameIdAppliedOnce!);
		this.AddTestCase(nameof(Dedup_DistinctIdsAllApplied), Dedup_DistinctIdsAllApplied!);
	}

	public partial async Task<nil> Dedup_SameIdAppliedOnce(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 同一條用戶事件送兩次（模擬 Follow 回放＋Sink 重送）。
		var Same = SessEvMk.UserMsg("只該出現一次");
		P.Apply(Same);
		P.Apply(Same);

		T(P.Items.Count == 1, $"同一 id 只該套用一次，實際 {P.Items.Count} 項");
		return NIL;
	}

	public partial async Task<nil> Dedup_DistinctIdsAllApplied(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		P.Apply(SessEvMk.UserMsg("第一則"));
		P.Apply(SessEvMk.UserMsg("第二則"));

		T(P.Items.Count == 2, $"不同 id 都該套用，實際 {P.Items.Count} 項");
		return NIL;
	}

	public partial void RegisterSeenWindow() {
		this.AddTestCase(nameof(SeenWindow_BelowLimitKept), SeenWindow_BelowLimitKept!);
		this.AddTestCase(nameof(SeenWindow_OldestEvictedAfterLimit), SeenWindow_OldestEvictedAfterLimit!);
	}

	public partial async Task<nil> SeenWindow_BelowLimitKept(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 少量事件回放後收縮：近條 id 全保留，同一條再送仍被去重。
		var Same = SessEvMk.UserMsg("近期事件");
		P.Apply(Same);
		P.CompactSeen();
		P.Apply(Same);

		T(P.Items.Count == 1, $"窗口內的 id 收縮後仍要去重，實際 {P.Items.Count} 項");
		return NIL;
	}

	public partial async Task<nil> SeenWindow_OldestEvictedAfterLimit(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 灌滿窗口＋１條再收縮：最舊那條被擠出窗口。
		SessEv? Oldest = null;
		for (var I = 0; I <= ChatEvProjector.SeenKeepWindow; I++) {
			var Ev = SessEvMk.UserMsg($"訊息 {I}");
			if (I == 0) {
				Oldest = Ev;
			}
			P.Apply(Ev);
		}
		P.CompactSeen();

		var CountBefore = P.Items.Count;
		// 被擠出窗口的舊 id 再送：設計取捨是「當作新事件再套一次」，
		// 這裡斷言的就是這個取捨成立（窗口外不做保證）。
		P.Apply(Oldest!);
		T(P.Items.Count == CountBefore + 1, $"窗口外最舊 id 應可再套用，實際差 {P.Items.Count - CountBefore}");
		return NIL;
	}
}
