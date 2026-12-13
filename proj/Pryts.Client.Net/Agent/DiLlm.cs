namespace Pryts.Client.Net.Agent;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Llm;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
模型接入的依賴注入裝配。

*為何需要宿主傳配置讀者*: 接入器的位址、金鑰、模型名都來自配置;
本程序集只依賴契約, 不認識配置檔長在哪, 故由宿主把 {{nameof(ICfgReader)}} 交進來。
""")]
public static partial class DiLlm{
	[Doc($$"""
	註冊模型接入器。
	#Prm[{{nameof(Cfg)}}][配置讀者; 例如客戶端的 `AppCfg.Inst`。]
	#Rtn[同一個 {nameof(IServiceCollection)}, 便於串接。]
	""")]
	public static partial IServiceCollection SetupLlm(this IServiceCollection z, ICfgReader Cfg);
}
