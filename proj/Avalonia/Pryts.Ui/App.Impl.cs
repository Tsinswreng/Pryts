namespace Pryts.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Pryts.Ui.Infra.Shell;
using Pryts.Ui.Views.Main;

public partial class App{

	public static partial Window MkMainWindow(){
		// 根視圖由 Declarative 的 ViewBase 組出來，它本身就是一個 Control，
		// 故桌面的 Window.Content 與單視圖的 MainView 掛的是同一個東西。
		// 視窗本身由桌面入口注入的工廠建立：Ui 不認識 `Window` 的平臺差異。
		var Factory = WindowFactory ?? throw new InvalidOperationException(
			"桌面入口必須注入視窗工廠（App.WindowFactory）；Ui 不自己建立 Window。"
		);
		return Factory.MkMain(new ViewMain());
	}

	public static partial Window MkDialogWindow(Control Content){
		var Factory = WindowFactory ?? throw new InvalidOperationException(
			"桌面入口必須注入視窗工廠（App.WindowFactory）；Ui 不自己建立 Window。"
		);
		return Factory.MkDialog(Content);
	}

	public override partial void Initialize(){
		// 純 C# 掛主題，取代 Avalonia 模板的 App.axaml（本專案不建任何 .axaml）。
		Styles.Add(new FluentTheme());
	}

	public override partial void OnFrameworkInitializationCompleted(){
		switch(ApplicationLifetime){
			case IClassicDesktopStyleApplicationLifetime Desktop:
				// 桌面（Windows／Linux）：關掉主視窗即退出。
				// 沒有工廠就代表入口層接錯了；這裡先拋, 不要等到視窗顯示才發現。
				if (WindowFactory is null) {
					throw new InvalidOperationException(
						"桌面入口必須注入視窗工廠（App.WindowFactory）；Ui 不自己建立 Window。"
					);
				}
				Desktop.MainWindow = MkMainWindow();
				break;

			case ISingleViewApplicationLifetime Single:
				// Android／Browser：沒有視窗，直接把根控件掛到唯一的視圖上。
				Single.MainView = new ViewMain();
				break;
		}

		base.OnFrameworkInitializationCompleted();
	}
}
