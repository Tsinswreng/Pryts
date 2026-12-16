namespace Pryts.Ui.Infra.Shell;

using Avalonia.Controls;
using Tsinswreng.CsCore;

[Doc("""
視窗建立的注入點。

*為何 Ui 不自己 new Window*: `Window` 只在桌面（Windows／Linux）存在；
Android／Browser 用單視圖生命週期，`new Window` 在那些平臺根本不能用。
故 Ui 只保留這個接口，實際建立由桌面入口層注入。

*為何分成主視窗與對話框*: 主視窗要自繪標題欄（無邊框、延伸到標題列），
對話框則保留系統標題列（使用者要能拖動與關閉），兩者的視窗選項不同。

*為何是接口而不是 `Func<Control, Window>`*: 兩個方法語義不同（主視窗與對話框的
裝飾、尺寸、擁有者行為都不同），用接口才不會在呼叫端用布林參數猜。
""")]
public interface IWindowFactory {
	[Doc("建立主視窗；內容通常是 `ViewMain`。")]
	Window MkMain(Control Content);

	[Doc("建立對話框視窗；內容由呼叫方給，擁有者由呼叫方用 `ShowDialog` 指定。")]
	Window MkDialog(Control Content);
}
