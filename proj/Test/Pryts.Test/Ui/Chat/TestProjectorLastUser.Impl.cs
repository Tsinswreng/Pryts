using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現：LastUserText 與 PrefixOfLastUser。
public partial class TestChatEvProjector {
	public partial void RegisterLastUserText() {
		this.AddTestCase(nameof(LastUserText_TracksLatestUserMsg), LastUserText_TracksLatestUserMsg!);
		this.AddTestCase(nameof(LastUserText_EmptyWhenNoUserMsg), LastUserText_EmptyWhenNoUserMsg!);
	}

	public partial async Task<nil> LastUserText_TracksLatestUserMsg(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 兩輪歷史：最後一條用戶文字應是第二則。
		P.Apply(SessEvMk.UserMsg("第一則"));
		P.Apply(SessEvMk.AssistantMsg("回覆一", null, "m"));
		P.Apply(SessEvMk.TurnEnd(SvcStopReason.EndTurn));
		P.Apply(SessEvMk.UserMsg("第二則"));

		T(P.LastUserText == "第二則", $"應記住最後一條用戶文字，實際 '{P.LastUserText}'");
		return NIL;
	}

	public partial async Task<nil> LastUserText_EmptyWhenNoUserMsg(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 只有助手訊息：沒有用戶文字。
		P.Apply(SessEvMk.AssistantMsg("回覆", null, "m"));
		T(P.LastUserText == "", $"沒有用戶訊息時應爲空，實際 '{P.LastUserText}'");
		return NIL;
	}

	public partial void RegisterPrefixOfLastUser() {
		this.AddTestCase(nameof(PrefixOfLastUser_PointsBeforeLastUserMsg), PrefixOfLastUser_PointsBeforeLastUserMsg!);
		this.AddTestCase(nameof(PrefixOfLastUser_NullWhenUserMsgIsFirst), PrefixOfLastUser_NullWhenUserMsgIsFirst!);
	}

	public partial async Task<nil> PrefixOfLastUser_PointsBeforeLastUserMsg(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// U1 A1 T1 U2：最後一條用戶訊息（U2）之前的事件是 T1。
		var U1 = SessEvMk.UserMsg("第一則");
		var A1 = SessEvMk.AssistantMsg("回覆一", null, "m");
		var T1 = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		var U2 = SessEvMk.UserMsg("第二則");
		P.Apply(U1);
		P.Apply(A1);
		P.Apply(T1);
		P.Apply(U2);

		var Prefix = P.PrefixOfLastUser();
		T(Prefix == T1.Id, $"前綴應是 T1 的 id，實際 '{Prefix}'");
		return NIL;
	}

	public partial async Task<nil> PrefixOfLastUser_NullWhenUserMsgIsFirst(obj? O) {
		var T = Assert.IsTrue;
		var P = new ChatEvProjector();

		// 用戶訊息是第一條：沒有「之前」。
		P.Apply(SessEvMk.UserMsg("開場"));
		T(P.PrefixOfLastUser() is null, "第一條就是用戶訊息時應回 null");
		return NIL;
	}
}
