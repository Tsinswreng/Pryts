namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
引擎配置的來源: 每次取值都從配置門面讀, 故界面改配置後下一步即生效。

*為何在 LocalClient 而不在 Biz*: 配置鍵族屬於客戶端(`Pryts.Client`),
而引擎所在的 `Pryts.Biz` 不該依賴它; 這層映射由本地客戶端這個裝配層負責。
""")]
public partial class SvcAgentCfgSrc : IAgentCfgSrc{
	[Doc("每次取用都重讀配置, 不缓存; 配置項很少, 讀取的代價遠小於「改了沒生效」的代價。")]
	public AgentCfg Cur{
		get{
			return new AgentCfg{
				MaxSteps = AppCfg.Inst.Get(KeysAppCfg.MaxSteps),
				CompactThreshold = AppCfg.Inst.Get(KeysAppCfg.CompactThreshold),
				PermMode = AppCfg.Inst.Get(KeysAppCfg.PermMode) == "readonly"
					? EPermMode.ReadOnly : EPermMode.Full,
				Model = AppCfg.Inst.Get(KeysAppCfg.Model),
				SubagentMaxPerSess = AppCfg.Inst.Get(KeysAppCfg.SubagentMaxPerSess),
				CompactPrompt = AppCfg.Inst.Get(KeysAppCfg.CompactPrompt),
				CmdGateEnabled = AppCfg.Inst.Get(KeysAppCfg.CmdGateEnabled) != 0,
				CmdGateRulesJson = AppCfg.Inst.Get(KeysAppCfg.CmdGateRules),
			};
		}
	}
}
