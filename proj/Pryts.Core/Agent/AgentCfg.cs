namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc("""
引擎運行時需要的配置。

*為何不直接讀 KeysAppCfg*: 配置鍵族在客戶端程序集, 而引擎在 Biz 與 Core;
讓 Biz 反向依賴客戶端會毀掉分層。故由宿主把配置映射成這個中立型別。
""")]
public class AgentCfg{
	[Doc("一輪之內最多走幾步。")]
	public i32 MaxSteps {get;set;} = 100;
	[Doc("上下文壓縮的觸發閾值, 以估算 token 計。")]
	public i32 CompactThreshold {get;set;} = 60000;
	[Doc("權限模式。")]
	public EPermMode PermMode {get;set;} = EPermMode.Full;
	[Doc("壓縮摘要的提示詞; 空串表示用引擎內建的。")]
	public str CompactPrompt {get;set;} = "";

	[Doc("同一會話最多同時存在幾個子智能體; 0 表示不限。")]
	public i32 SubagentMaxPerSess {get;set;} = 4;

	[Doc("命令閘門是否啟用; 關掉之後 bash 不再攔危險命令。")]
	public bool CmdGateEnabled {get;set;} = true;

	[Doc("命令閘門規則的 JSON 陣列; 空串表示用工具內建的一組預設規則。")]
	public str CmdGateRulesJson {get;set;} = "";

	[Doc("預設模型名。")]
	public str Model {get;set;} = "";
}

[Doc("引擎配置的來源。宿主在裝配時提供; 引擎每次取當前值, 以便界面改配置後即時生效。")]
public interface IAgentCfgSrc{
	[Doc("當前的引擎配置。")]
	AgentCfg Cur {get;}
}
