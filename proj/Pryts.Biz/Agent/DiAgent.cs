namespace Pryts.Biz.Agent;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Agent;
using Tsinswreng.CsCore;

[Doc($$"""
轡的引擎裝配: 會話存儲、提示詞、壓縮、權限、循環。

*不放模型接入*: 接入器在網路層(`Pryts.Client.Net`), 由宿主先呼叫 `SetupLlm` 註冊;
本裝配只負責與協議無關的部分, 故 Biz 不必反向依賴網路層。
*不放工具*: 工具集由 {{nameof(Tools.DiTools.SetupTools)}} 自己註冊, 本方法呼叫它。
""")]
public static partial class DiAgent{
	[Doc($$"""
	註冊引擎。
	#Prm[{{nameof(Cfg)}}][引擎配置來源; 宿主提供, 以便界面改配置後即時生效。]
	#Rtn[同一個 {nameof(IServiceCollection)}, 便於串接。]
	""")]
	public static partial IServiceCollection SetupAgent(this IServiceCollection z, IAgentCfgSrc Cfg);
}
