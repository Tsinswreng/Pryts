namespace Pryts.Windows;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Pryts.Core.Infra;
using Pryts.Core.Infra.I18n;
using Pryts.Core.Infra.Log;
using Pryts.Biz.LocalClient;
using Pryts.Ui;

[Doc($$"""
Windows 入口層的依賴注入裝配（程序集 `Pryts.Core.Windows` → {nameof(DiWindows)}）。

*寫法照文檔約定*：`public static class DiXxx` ＋ `SetupXxx(this IServiceCollection z)`。
一個程序集一處裝配，入口的 `MkServices` 只剩「呼叫它」。
""")]
public static class DiWindows {
	[Doc("註冊本宿主需要的服務：儲存區、日誌出口，以及共用的 UI 層。")]
	public static IServiceCollection SetupWindows(
		this IServiceCollection z
	) {
		// 1: 應用儲存區根目錄。桌面取可執行檔所在目錄。
		z.AddSingleton<I_GetBaseDir>(AppDirBaseDirMgr.Inst);

		// 2: 日誌出口。「主控台 ＋ 檔案」雙寫：從終端跑能當場看到，
		//    雙擊啟動（WinExe 沒有終端）則留下 logs/<應用名>.log 事後查。
		z.AddAppLog(MkrLogger.ConsoleEtFile(App.AppName));

		// 2.5: i18n 來源。排在日誌之後，因為語言包缺失與語言退回都要留痕。
		//      必須早於 SetupUi，界面首次組裝就會取文案。
		AppI18n.Setup(new DirLangPackSrc(AppDirBaseDirMgr.Inst), AppCfg.Inst.Get(KeysAppCfg.Lang));

		// 3: 本地客戶端的轡裝配（配置門面、模型接入、引擎與工具）。
		//    必須早於 SetupUi: 視圖解析 Vm 時就會向容器要 IAgentSvc 之類的服務。
		z.SetupLocalClient();

		// 4: 共用的 UI 層（內部會先接上共享層的 SetupCore）。
		z.SetupUi();

		return z;
	}
}
