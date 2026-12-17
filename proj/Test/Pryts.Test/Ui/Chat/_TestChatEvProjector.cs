using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 主檔：取被測對象，把各分片串起來。
// 被測的是純投影器（不依賴引擎與容器），用例直接餵事件斷言輸出。
public partial class TestChatEvProjector : Tester {
	ChatEvProjector Projector = new();

	public override void Init() {
		RegisterDedup();
		RegisterSeenWindow();
		RegisterLastUserText();
		RegisterPrefixOfLastUser();
	}
}
