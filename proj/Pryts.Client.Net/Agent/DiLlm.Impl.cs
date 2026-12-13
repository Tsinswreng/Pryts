namespace Pryts.Client.Net.Agent;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Llm;
using Tsinswreng.CsCfg;

public static partial class DiLlm{

	public static partial IServiceCollection SetupLlm(this IServiceCollection z, ICfgReader Cfg){
		// 接入器持有 HttpClient, 設計上跨請求重用, 故為單例。
		z.AddSingleton<ILLM>(_ => new SvcLlmOpenAi(Cfg));
		return z;
	}
}
