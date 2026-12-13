namespace Pryts.Browser;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;
using Pryts.Core.Infra;
using Pryts.Core.Infra.Log;
using Pryts.Ui;

[Doc($$"""
Browser 入口層的依賴注入裝配（程序集 `Pryts.Core.Browser` → {nameof(DiBrowser)}）。

*沒有檔案系統*：儲存區註冊 {nameof(NoBaseDirMgr)}（取用時明確拋出），
免得日後有人在 WASM 上寫檔卻靜默失敗。日誌走主控台——WASM 的 stdout 被導向開發者工具。

*配置也不接檔案源*：雙源是兩份 JSON 檔案，WASM 上沒有可寫的檔案系統，
故這裡不呼叫 `AppCfg.Inst.Setup(...)`。門面照樣註冊進容器，
只是沒有任何源——取值一律退回鍵上宣告的默認值，寫入一律回 false。
要讓瀏覽器版也能配，得另外給一個「內嵌資源」或「同源 HTTP」的源，那是另一件事。
""")]
public static class DiBrowser {
	[Doc("註冊本宿主需要的服務：明確拒絕的儲存區、主控台日誌，以及共用的 UI 層。")]
	public static IServiceCollection SetupBrowser(
		this IServiceCollection z
	) {
		// 1: 沒有檔案系統，故用「明確拒絕」的實現。
		z.AddSingleton<I_GetBaseDir>(NoBaseDirMgr.Inst);

		// 2: 配置源不接（見類別說明）。AppCfg.Inst 在容器裏仍是同一個門面，只是空的。

		// 3: 日誌出口：主控台（開發者工具的 Console）。
		z.AddAppLog(MkrLogger.Console(App.AppName));

		// 4: 共用的 UI 層（內部會先接上共享層的 SetupCore，其中含配置門面的註冊）。
		z.SetupUi();

		return z;
	}
}
