namespace Pryts.Ui;

using Pryts.Client.Infra;
using Pryts.Client.Infra.Cfg;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Cfg;
using Pryts.Core.Domains.User.Svc;
using Pryts.Client.Net;
using Pryts.Ui.Views.Main;
using Pryts.Ui.Views.Account;

[Doc($$"""
UI 層的依賴注入裝配（程序集 `Pryts.Core.Ui` → {nameof(DiUi)}）。

*寫法照文檔約定*：`public static class DiXxx` ＋ `SetupXxx(this IServiceCollection z)`。

*為何集中在 Ui 而不是各入口層*：界面要什麼依賴，只有 UI 層自己知道；
入口層只負責「本平臺服務 ＋ 呼叫 {nameof(SetupUi)}」。這樣四份入口的差異只剩日誌與儲存區實現。

*生命週期*：{nameof(UserSession)}、{nameof(IHttpCaller)}、{nameof(ISvcUser)} 都是單例——
令牌與 HttpClient 都必須跨頁共用；Vm 則是每次建立視圖一份。
""")]
public static class DiUi {
	[Doc($$"""
	註冊 UI 層需要的全部服務，並先把共享層的服務接上。
	#Rtn[同一個 {nameof(IServiceCollection)}，便於串接。]
	""")]
	public static IServiceCollection SetupUi(
		this IServiceCollection z
	) {
		// 1: 共享層（I18n、型別元資料）。
		z.SetupCore();

		// 2: 客戶端的配置門面。三個寬度都指向 AppCfg.Inst 那一個實例。
		//    前提是宿主已經先做過 AppCfg.Inst.Setup(...)，見 DiCfg 的說明。
		z.SetupCfg(AppCfg.Inst);

		// 3: 服務端位址。默認本機；配置裡寫了就聽配置——
		//    移動端連不到 localhost，這一項一定要能被配置覆寫。
		var BaseUrl = AppCfg.Inst.Get(KeysAppCfg.ServerBaseUrl);
		if (!str.IsNullOrWhiteSpace(BaseUrl)) {
			DfltBaseUrl.Inst._BaseUrl = BaseUrl;
		}
		z.AddSingleton<I_GetBaseUrl>(DfltBaseUrl.Inst);

		// 4: 會話狀態與 HTTP 門面：必須單例，否則換頁就丟登錄。
		z.AddSingleton<UserSession>();
		z.AddSingleton<IHttpCaller, HttpCaller>();
		z.AddSingleton<ISvcUser, ClientUser>();

		// 5: ViewModel：每次建立視圖一份，避免上一頁的輸入殘留到下一頁。
		//    VmMain 刻意不註冊：它沒有任何依賴，且構造器是 protected（禁止外部 new）。
		//    容器對「已註冊但無法建構」的服務會直接拋，不會回 null，
		//    故 Di.DiOrMk<VmMain>() 的「退回 Mk()」分支永遠走不到，反而讓視圖一建立就崩。
		//    交給 DiOrMk 走 Mk() 即可。
		z.AddTransient<VmAccount>();

		// 轡的視圖模型: 有依賴, 必須由容器建, 不能走 Mk() 退回。
		// 主窗體要會話存儲與引擎; 對話區要引擎。
		z.AddTransient<Pryts.Ui.Views.Main.VmMain>();
		z.AddTransient<Pryts.Ui.Views.Chat.VmChat>();

		return z;
	}
}

