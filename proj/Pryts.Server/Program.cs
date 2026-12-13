namespace Pryts.Server;

using Pryts.Core;
using Pryts.Biz.Server;

using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tsinswreng.CsCore;
using Tsinswreng.CsCfg;
using Pryts.Core.Infra.Json;
using Pryts.Core.Infra.Log;
using Pryts.Biz.Server.Db.Migrations;
using Pryts.Server.Http;
using Pryts.Biz.Server.Infra.Cfg;
using Pryts.Biz.Agent;
using Pryts.Biz.Agent.Acp;
using Pryts.Biz.Agent.Mcp;
using Pryts.Biz.LocalClient;
using Pryts.Biz.LocalClient.Infra;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra.Cfg;
using Pryts.Server.Headless;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Microsoft.Extensions.DependencyInjection;

[Doc($$"""
服務端進程入口。

*兩個子命令*：
- 無參數：正常啟動 HTTP 服務；
- `--migrate`：只跑遷移然後退出（部署腳本用，避免「服務起來了但表沒建」）。

*順序很要緊*：配置 → 數據源與表 → 容器 → 中間件 → 路由。
`ServerDb` 在容器建立之前取用是刻意的：表元資料必須在 `AddCsSqlPostgres` 之前配好。
""")]
public static class Program {
	[Doc("""
	進程入口。

	*兩條路徑*:
	- 帶 `--acp`: 作為 ACP agent 端跑在 stdio 上, 由編輯器或其他 ACP 客戶端驅動。
	  此路徑不得初始化任何會往標準輸出寫字的日誌器, 否則協議流會被污染。
	- 其餘: 正常啟動 HTTP 服務。
	""")]
	public static async Task Main(str[] Args) {
		// 0: ACP 模式先於一切。它不建 WebApplication, 也不往 stdout 寫任何非協議內容。
		if(Args.Contains("--acp", StringComparer.OrdinalIgnoreCase)){
			await RunAcp(Args, default);
			return;
		}

		// 0.5: 無界面模式 (`--run` / `--list`)。同樣不建 WebApplication、也不碰數據庫;
		//      只裝配本地客戶端, 跑一輪或列出會話, 以退出碼表達成敗。
		//      標準輸出只留正文或 JSONL, 日誌與工具摘要一律 stderr。
		if(HeadlessHost.IsHeadless(Args)){
			Environment.ExitCode = await HeadlessHost.Run(Args, default);
			return;
		}

		// 1: 日誌。宿主有終端，故用主控台。
		AppLog.Inst.InnerLogger = MkrLogger.Console(nameof(Pryts.Server));

		// 2: 配置門面先接上，之後 ServerDb 才能讀 Pg 鍵。
		//    必須早於建 Builder：Kestrel 的監聽端口就是從配置讀的。
		//    用執行檔目錄而不是當前工作目錄——從服務管理器或捷徑啟動時，工作目錄可以是任何地方。
		ServerCfg.Inst.Setup(AppContext.BaseDirectory);

		// 3: 不把命令列參數交給 ASP.NET 的配置系統：本服務端不用 IConfiguration，
		//    `--migrate` 由下面的 Args 自己判斷。傳空集合是刻意的，避免出現「兩套配置」的錯覺。
		var Builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [] });

		Builder.WebHost.UseKestrel(o => {
			o.ListenAnyIP(ServerCfg.Inst.Get(KeysServerCfg.Http.Port));
		});

		// 3: JSON：把源生成上下文放進解析器鏈首位（AOT 必需）。
		//    這裡只影響「框架自己會序列化的場合」（minimal API 的請求體綁定、ProblemDetails）；
		//    響應體一律走 HttpRtn/WireJson，用同一份 AppJsonCtx。
		Builder.Services.ConfigureHttpJsonOptions(o => {
			o.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonCtx.Default);
			o.SerializerOptions.PropertyNamingPolicy = null;
			o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
		});

		// 4: 異常與業務服務。
		Builder.Services.AddExceptionHandler<GlobalErrHandler>();
		Builder.Services.AddProblemDetails();
		Builder.Services.SetupServer();

		var App = Builder.Build();
		App.UseExceptionHandler();

		// 5: 遷移子命令。
		if (Args.Contains("--migrate", StringComparer.OrdinalIgnoreCase)) {
			await App.Services.GetRequiredService<FullInit>().Up(default);
			AppLog.Info("遷移完成。");
			return;
		}

		// 6: 認證 → 路由。認證只識別身份，不攔匿名請求。
		App.UseMiddleware<TokenAuthMidware>();
		CtrlrUser.Map(App.MapGroup("/"));

		AppLog.Info($"服務啟動：http://0.0.0.0:{ServerCfg.Inst.Get(KeysServerCfg.Http.Port)}");
		await App.RunAsync();
		return;
	}

	[Doc("""
	跑 ACP 模式: 裝配轡的服務, 把 stdin/stdout 交給協議宿主。

	*為何不呼叫 SetupUi*: 這條路徑沒有界面; 裝配只到本地客戶端那一層。
	*日誌*: 一律走 stderr, 標準輸出只承載 JSON-RPC。
	""")]
	static async Task<nil> RunAcp(IList<str> Args, CT Ct){
		// 日誌只能去 stderr: 標準輸出整個留給 JSON-RPC。
		// 把 Console.Out 導向 stderr, 任何走主控台日誌的元件都不會污染協議流;
		// AcpStdioHost 用 Console.OpenStandardOutput() 直接拿作業系統句柄, 不受這一行影響。
		Console.SetOut(Console.Error);
		AppLog.Inst.InnerLogger = MkrLogger.Console(nameof(Pryts.Server));

		// 配置是啟動期事實: 先接上配置門面, 引擎與接入器都向它取值。
		// `--cfg <路徑>` 指定只讀那份; 沒給時用應用儲存區下的 App.jsonc。
		AppCfg.Inst.Setup(AppDirBaseDirMgr.Inst, AppCfg.ParseRoCfgPath(Args));

		var SvcColct = new ServiceCollection();
		SvcColct.SetupCore();
		SvcColct.SetupLocalClient();
		// MCP 宿主只實作 IAsyncDisposable, 容器必須異步釋放, 否則退出時會在 Dispose 拋例外。
		await using var Provider = SvcColct.BuildServiceProvider();
		Di.SvcProvider = Provider;

		var Svc = Provider.GetRequiredService<IAgentSvc>();
		var Store = Provider.GetRequiredService<ISessionStore>();

		// MCP 伺服器跟隨 ACP 會話的生命週期: 進場載入, 離場回收。
		var McpHost = Provider.GetRequiredService<IMcpHost>();
		try{
			await LocalClientBoot.Start(McpHost, Ct);
			// 把配置裡的模型帶進 ACP 的行為設定: 客戶端的 model 下拉才有當前值與可選值,
			// 而不是一個空的下拉。模型清單目前只有一個鍵(config.Model), 故清單也只有它。
			var Model = AppCfg.Inst.Get(KeysAppCfg.Model);
			var AcpCfg = new AcpServerCfg {
				DefaultModel = str.IsNullOrWhiteSpace(Model) ? null : Model,
				ModelOptions = str.IsNullOrWhiteSpace(Model) ? [] : [Model],
			};
			await AcpStdioHost.Run(
				Console.OpenStandardInput(),
				Console.OpenStandardOutput(),
				Svc, Store, AcpCfg, Ct
			);
		} finally{
			// 不論協議正常結束或被中斷, 子進程都要收掉, 否則會留下孤兒。
			await LocalClientBoot.Stop(McpHost, Ct);
		}
		return NIL;
	}
}


