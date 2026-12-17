//Impl: 聲明見 DiWeb.cs。
namespace Pryts.Biz.Agent.Web;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Tools;

public static partial class DiWeb{
	public static partial IServiceCollection SetupWeb(this IServiceCollection z, bool AllowPrivate = false){
		// 1: 選項與抓取器是單例; 搜尋器依賴同一個抓取器。
		//    SSRF 開關由宿主從配置讀出後傳入, 這裡不自己去碰配置門面。
		z.AddSingleton(new OptWeb { AllowPrivate = AllowPrivate });
		z.AddSingleton(_ => new SvcWebFetch());
		// 搜尋器有兩個構造子(抓取器版/策略版); 顯式用工廠指明走抓取器版
		// (內部組默認的 DuckDuckGo 後端), 免得 DI 在多構造子之間猜。
		z.AddSingleton(Sp => new SvcWebSearch(Sp.GetRequiredService<SvcWebFetch>()));

		// 2: 以 ITool 註冊, 供 SvcToolRegistry 的構造子收集。
		z.AddSingleton<ITool, ToolWebFetch>();
		z.AddSingleton<ITool, ToolWebSearch>();
		return z;
	}
}
