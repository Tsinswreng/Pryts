namespace Pryts.Biz.Agent.Tools;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
工具集的依賴注入裝配。

*為何放這裡*：工具與任務管理器必須用同一批單例——
`bash` 起的後台任務要能被 `job_output`／`job_kill` 看到，
若每個工具各自 new 一個 {{nameof(SvcJobs)}}，兩邊就是兩個世界。

*註冊形狀*：每個工具以 {{nameof(ITool)}} 註冊，{{nameof(SvcToolRegistry)}} 的構造子收
{{nameof(IEnumerable<ITool>)}}，容器會把上面註冊的工具全部注入。
宿主只要再 `z.SetupTools();` 就能拿到 {{nameof(IToolRegistry)}}。
""")]
public static partial class DiTools {
	[Doc($$"""
	註冊工具集與背景任務管理器。
	#Rtn[同一個 {nameof(IServiceCollection)}，便於串接。]
	""")]
	public static partial IServiceCollection SetupTools(this IServiceCollection z);
}
