using Pryts.Ui.Infra;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

[Doc("""
對話區 ViewModel 的測試類主檔：只把各分片掛起來，不寫用例。

分片：
- TestChatSend      發送、增量接到氣泡、事件去重
- TestChatTool      工具卡片狀態轉換
- TestChatControl   停止、重新生成、純文字截斷

*為何只測 Vm*: 控件樹的行為（滾動、虛擬化、樣式）在無界面測試裡沒有意義，
能測的是「事件進來之後 Vm 的狀態對不對」；視圖只負責把這些狀態綁到控件。
""")]
public partial class TestVmChat : Tester {
	public override void Init() {
		RegisterChatSend();
		RegisterChatTool();
		RegisterChatControl();
		RegisterChatTodo();
		RegisterChatSlash();
	}

	[Doc("建一個不碰容器、不碰 Avalonia 的 Vm；所有事件都在當前線程就地套用。")]
	internal static Pryts.Ui.Views.Chat.VmChat MkVm(FakeAgentSvc Fake) {
		// PostToUi／IsOnUi 留空：RunOnUi 會就地執行，測試結果不受調度器影響。
		return Pryts.Ui.Views.Chat.VmChat.Mk(Fake);
	}

	[Doc($$"""
	等到某個條件成立。
	*為何需要*: 有些流程（切換會話後的 Follow）是由 Vm 的背景工作啟動，
	沒有可 await 的把手；測試只能等它把狀態改到位，並用超時避免卡死。
	""")]
	internal static async Task<bool> WaitUntil(Func<bool> Cond, i32 TimeoutMs = 3000) {
		var Deadline = Environment.TickCount64 + TimeoutMs;
		while (Environment.TickCount64 < Deadline) {
			if (Cond()) {
				return true;
			}
			await Task.Delay(10);
		}
		return Cond();
	}
}
