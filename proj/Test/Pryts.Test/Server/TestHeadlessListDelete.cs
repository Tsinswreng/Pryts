using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 本分片: --list 與 --delete 入口。
public partial class TestHeadlessRunner{
	public partial void RegisterListDelete();
	public partial Task<nil> List_EmptyRoot_OkAndNoRows(obj? O);
	public partial Task<nil> List_WithSessions_OkAndRows(obj? O);
	public partial Task<nil> Delete_MissingSession_BadArgs(obj? O);
	public partial Task<nil> Delete_ExistingSession_OkAndGone(obj? O);
}
