namespace Pryts.Server.Headless;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
把引擎事件接到無界面輸出上。

*只轉發已提交事件*: 正文以 AssistantMsg 為準，增量不另外輸出——否則同一段話會被寫兩次。
*不阻塞*: 契約要求事件回調盡快返回；這裡只做格式化與寫出。
""")]
public class HeadlessSink : IAgentEvSink {
	[Doc("輸出端；測試可換成收集器。")]
	public HeadlessOutput Output { get; set; }

	[Doc("建構子；輸出端不可為 null。")]
	public HeadlessSink(HeadlessOutput Output) {
		this.Output = Output;
	}

	public Task OnEv(SessEv Ev, CT Ct) {
		Output.EmitEv(Ev);
		return Task.CompletedTask;
	}

	public Task OnDelta(AgentDelta Delta, CT Ct) {
		// 瞬時增量不輸出：本命令要的是可管線的正文，不是逐字動畫。
		return Task.CompletedTask;
	}
}
