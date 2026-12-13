namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
把引擎的事件接收端接到 ACP 出口上。

*它是引擎與協議之間唯一的接縫*: 引擎只認 {{nameof(IAgentEvSink)}},
ACP 只認 {{nameof(IAcpOut)}}; 本類負責把前者投影成後者要的 `session/update` 通知。
*回調不得阻塞*: 契約要求事件回調盡快返回; 這裡只做投影與寫出, 不等待任何決策。
""")]
public partial class AcpSink : IAgentEvSink {
	[Doc("協議出口。")]
	public IAcpOut Out { get; set; }

	[Doc("本輪的投影器; 由 prompt 處理器建立, 每輪一個。")]
	public AcpEvProjector Projector { get; set; }

	[Doc("本輪所屬會話 id。")]
	public str SessId { get; set; }

	[Doc("""
	建一個接收端。

	#Prm[Out][協議出口]
	#Prm[Projector][本輪的投影器]
	#Prm[SessId][會話 id]
	""")]
	public partial AcpSink(IAcpOut Out, AcpEvProjector Projector, str SessId);

	[Doc("""
	#See[{{nameof(IAgentEvSink.OnEv)}}]
	""")]
	public partial Task OnEv(SessEv Ev, CT Ct);

	[Doc("""
	#See[{{nameof(IAgentEvSink.OnDelta)}}]
	""")]
	public partial Task OnDelta(AgentDelta Delta, CT Ct);

	[Doc("""
	把一批 update 物件逐條包成 `session/update` 通知送出。

	#Prm[Updates][update 物件 JSON 的清單]
	#Prm[Ct][取消令牌]
	""")]
	private partial Task Send(IList<str> Updates, CT Ct);
}
