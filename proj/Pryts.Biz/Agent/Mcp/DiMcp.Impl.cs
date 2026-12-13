//Impl: 聲明見 DiMcp.cs。
namespace Pryts.Biz.Agent.Mcp;

using Microsoft.Extensions.DependencyInjection;

public static partial class DiMcp{
	public static partial IServiceCollection SetupMcp(this IServiceCollection z, IMcpCfgSrc Cfg){
		// 1: 清單來源與選項都是單例; 宿主依賴兩者與工具註冊表。
		z.AddSingleton<IMcpCfgSrc>(Cfg);
		z.AddSingleton<OptMcp>();
		z.AddSingleton<SvcMcpHost>();
		// 宿主(入口)只認接口; 與具體型別指向同一個實例, 否則兩邊各拿一個 host。
		z.AddSingleton<IMcpHost>(Sp => Sp.GetRequiredService<SvcMcpHost>());
		return z;
	}
}
