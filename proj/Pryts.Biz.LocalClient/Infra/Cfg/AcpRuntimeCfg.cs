namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
由客戶端配置生成 ACP 行爲設定(AcpServerCfg)的門面。

*爲何不放 Biz/Agent/Acp*: 拼裝要讀客戶端配置鍵族({{nameof(Pryts.Client.Infra.Cfg.KeysAppCfg)}})
與模型目錄({{nameof(Pryts.Client.Infra.Cfg.ModelCatalog)}}), 而 Biz 是 Client 的上游、
不能反向引用; 「配置 → ACP 設定」屬於裝配職責, 與 SvcAgentCfgSrc/SvcModelCapSrc 同居本層。
ACP 協議本體不認識配置, 依賴方向保持 Biz→Core 單向。

*與 UI 的一致性*: 模型清單走 {{nameof(Pryts.Client.Infra.Cfg.ModelCatalog)}} 的兼容攤平
(Providers 未配置時攤舊全局鍵), 「當前模型不在清單時附加保留」與界面下拉同一規則——
UI 下拉與 ACP 公布的模型清單不會漂移。
""")]
public static partial class AcpRuntimeCfg {

	[Doc($$"""
	從任一配置讀者組一份 ACP 設定。

	*讀的是哪些*: Providers／DefaultProvider／Model(當前模型)／ContextWindow。
	缺省時全部落在鍵上聲明的默認值, 不拋——ACP 應該在「沒配模型」時也能起,
	客戶端只是看到空的模型下拉。

	#Prm[Cfg][任一配置讀者; 宿主傳 AppCfg.Inst 即全局配置, 測試可傳假讀者。]
	#Rtn[可直接交給 AcpStdioHost.Run 的行爲設定。]
	""")]
	public static partial AcpServerCfg Mk(ICfgReader Cfg);

	[Doc($$"""
	{{nameof(Mk)}} 的便捷重載: 直接讀全局配置門面。
	""")]
	public static partial AcpServerCfg MkFromAppCfg();
}
