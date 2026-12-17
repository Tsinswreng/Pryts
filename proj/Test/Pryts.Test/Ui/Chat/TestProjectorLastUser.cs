using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本分片：LastUserText 與 PrefixOfLastUser（重新生成的分叉定位）。
public partial class TestChatEvProjector {
	public partial void RegisterLastUserText();

	///回放歷史後，LastUserText 是最後一條用戶訊息的文字。
	public partial Task<nil> LastUserText_TracksLatestUserMsg(obj? O);

	///沒有用戶訊息時是空字串。
	public partial Task<nil> LastUserText_EmptyWhenNoUserMsg(obj? O);

	public partial void RegisterPrefixOfLastUser();

	///有前綴時，回傳「最後一條用戶訊息之前」的事件 id。
	public partial Task<nil> PrefixOfLastUser_PointsBeforeLastUserMsg(obj? O);

	///用戶訊息是第一條（沒有「之前」）時回 null。
	public partial Task<nil> PrefixOfLastUser_NullWhenUserMsgIsFirst(obj? O);
}
