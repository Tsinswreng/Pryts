namespace Pryts.Windows;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

using Microsoft.Extensions.DependencyInjection;

using Pryts.Biz.Agent.Mcp;
using Pryts.Biz.LocalClient;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Cfg;
using Pryts.Core.Infra.Log;
using Pryts.Ui;
using Pryts.Ui.Infra.Shell;

public static partial class Program{

	[STAThread]
	public static partial void Main(str[] Args){
		// step 1: 先建容器並交給業務層的 Di 門面。
		//         Ui 層的視圖透過 Di.DiOrMk<T>() 取得 ViewModel，
		//         故這一步必須早於任何視圖被建立。
		// 配置是啟動期事實：先讀 --cfg、把兩個源接起來，再建容器。
		// 其餘參數照舊交給 Avalonia。
		var RoCfgPath = AppCfg.ParseRoCfgPath(Args);
		AppCfg.Inst.Setup(AppDirBaseDirMgr.Inst, RoCfgPath);

		Di.SvcProvider = MkServices();

		// step 1.5: 接上 MCP 伺服器。清單為空時是瞬時;
		//            單個伺服器失敗只警告, 不擋啟動(見 LocalClientBoot 的說明)。
		var McpHost = Di.SvcProvider.GetRequiredService<IMcpHost>();
		LocalClientBoot.Start(McpHost, default).GetAwaiter().GetResult();

		// step 1.8: 視窗工廠。Ui 不能 new Window（Android／Browser 沒有這個型別），
		//           故由桌面入口注入；主視窗要自繪標題欄，所以選 BorderOnly + 延伸到標題列。
		App.WindowFactory = new WindowsWindowFactory();

		// step 2: 桌面生命週期。本應用只有一個視窗，關掉它就等於退出。
		var lifetime = new ClassicDesktopStyleApplicationLifetime{
			Args = Args,
			ShutdownMode = ShutdownMode.OnMainWindowClose,
		};

		// step 3: 配置 Avalonia 並啟動。
		//         主視窗不在這裡建立，而是由 App.OnFrameworkInitializationCompleted
		//         依生命週期掛載——這樣同一份 App 在 Android／Browser 的單視圖
		//         生命週期下也能用。
		AppBuilder.Configure<App>()
			.UsePlatformDetect()
			.WithInterFont()
			.LogToTrace()
			.SetupWithLifetime(lifetime);

		lifetime.Start(Args);

		// step 4: 視窗關閉、生命週期結束後收掉 MCP 子進程。
		LocalClientBoot.Stop(McpHost, default).GetAwaiter().GetResult();
	}

	private static partial IServiceProvider MkServices(){
				var Svc = new ServiceCollection();

		// 本平臺的全部註冊都集中在 DiWindows（依賴注入裝配的約定：一處裝配、入口只呼叫）。
		Svc.SetupWindows();

		return Svc.BuildServiceProvider();
	}

}
