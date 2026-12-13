//Impl: 聲明見 DiWeb.cs。
namespace Pryts.Biz.Agent.Web;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Tools;

public static partial class DiWeb{
	public static partial IServiceCollection SetupWeb(this IServiceCollection z){
		// 1: 選項與抓取器是單例; 搜尋器依賴同一個抓取器。
		z.AddSingleton<OptWeb>();
		z.AddSingleton(_ => new SvcWebFetch());
		z.AddSingleton<SvcWebSearch>();

		// 2: 以 ITool 註冊, 供 SvcToolRegistry 的構造子收集。
		z.AddSingleton<ITool, ToolWebFetch>();
		z.AddSingleton<ITool, ToolWebSearch>();
		return z;
	}
}
