namespace Pryts.Windows;

using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Pryts.Ui.Infra.Shell;
using Tsinswreng.CsCore;

[Doc("WindowsWindowFactory 的實現。")]
public partial class WindowsWindowFactory {
	public partial Window MkMain(Control Content) {
		return new Window {
			Title = "Pryts",
			Width = 1280,
			Height = 800,
			MinWidth = 900,
			MinHeight = 600,
			WindowStartupLocation = WindowStartupLocation.CenterScreen,
			Background = AppTheme.WindowBg,
			CornerRadius = new CornerRadius(0),
			// 自繪標題欄: 系統只留邊框與縮放, 標題列由 ViewMain 畫。
			WindowDecorations = WindowDecorations.BorderOnly,
			ExtendClientAreaToDecorationsHint = true,
			ExtendClientAreaTitleBarHeightHint = AppTheme.TitleBarHeight,
			Content = Content,
		};
	}

	public partial Window MkDialog(Control Content) {
		// 對話框保留系統標題列: 使用者要能拖動與關閉, 而且它不需要與主視窗一致的視覺。
		return new Window {
			Title = "Pryts",
			SizeToContent = SizeToContent.WidthAndHeight,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Background = AppTheme.WindowBg,
			CornerRadius = new CornerRadius(0),
			Content = Content,
		};
	}
}
