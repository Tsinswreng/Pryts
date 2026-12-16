namespace Pryts.Windows;

using Avalonia.Controls;
using Pryts.Ui.Infra.Shell;
using Tsinswreng.CsCore;

[Doc("""
Windows 的視窗工廠。

*為何放在入口層*: `new Window` 只在桌面可用；Ui 是四個平臺共用的，
不該認識這個型別。這裡是唯一知道「現在跑在桌面上」的地方。

*主視窗為何是 BorderOnly*: 標題欄由 `ViewMain` 自繪，系統只保留邊框與縮放；
`ExtendClientAreaTitleBarHeightHint` 要與 `AppTheme.TitleBarHeight` 一致，
否則自繪的 Bar 會與系統認定的可拖曳區錯位。
""")]
public partial class WindowsWindowFactory : IWindowFactory {
	[Doc("建立主視窗；內容通常是 `ViewMain`。")]
	public partial Window MkMain(Control Content);

	[Doc("建立對話框；保留系統標題列。")]
	public partial Window MkDialog(Control Content);
}
