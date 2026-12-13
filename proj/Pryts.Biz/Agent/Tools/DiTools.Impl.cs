namespace Pryts.Biz.Agent.Tools;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Tools;

// 實現文件：只放 DiTools 的函數實現，聲明見 DiTools.cs。
public static partial class DiTools {
	public static partial IServiceCollection SetupTools(this IServiceCollection z) {
		// 1: 背景任務管理器是單例；bash 與三個 job 工具共用。
		z.AddSingleton<SvcJobs>();

		// 2: 工具本身無狀態（除了注入的管理器），全部單例。
		z.AddSingleton<ITool, ReadFileTool>();
		z.AddSingleton<ITool, WriteFileTool>();
		z.AddSingleton<ITool, EditFileTool>();
		z.AddSingleton<ITool, GlobTool>();
		z.AddSingleton<ITool, GrepTool>();
		z.AddSingleton<ITool, BashTool>();
		z.AddSingleton<ITool, JobListTool>();
		z.AddSingleton<ITool, JobOutputTool>();
		z.AddSingleton<ITool, JobKillTool>();

		// 3: 註冊表也註冊成單例，並讓 IToolRegistry 指向同一個實例，
		//    避免解析兩次拿到兩份清單。
		z.AddSingleton<SvcToolRegistry>();
		z.AddSingleton<IToolRegistry>(Sp => Sp.GetRequiredService<SvcToolRegistry>());

		return z;
	}
}
