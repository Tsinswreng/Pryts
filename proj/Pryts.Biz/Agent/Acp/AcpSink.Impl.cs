namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpSink)}} 的實現。")]
public partial class AcpSink {
	public partial AcpSink(IAcpOut Out, AcpEvProjector Projector, str SessId) {
		// 1: 三個依賴都必須有; 少任何一個都送不出可辨識的更新。
		this.Out = Out ?? throw new ArgumentNullException(nameof(Out));
		this.Projector = Projector ?? throw new ArgumentNullException(nameof(Projector));
		this.SessId = SessId;
	}

	public partial async Task OnEv(SessEv Ev, CT Ct) {
		// 1: 只投影已提交事實; 投影結果可能是零條(例如輪次結束)。
		var Updates = Projector.ProjectEv(Ev);
		if (Updates.Count == 0) {
			return;
		}
		// 2: 逐條送出; 協議要求按發生順序, 故不並行。
		await Send(Updates, Ct).ConfigureAwait(false);
	}

	public partial async Task OnDelta(AgentDelta Delta, CT Ct) {
		// 1: 增量是瞬時的, 不進日誌; 這裡只負責把它即時變成串流更新。
		var Updates = Projector.ProjectDelta(Delta);
		if (Updates.Count == 0) {
			return;
		}
		await Send(Updates, Ct).ConfigureAwait(false);
	}

	private partial async Task Send(IList<str> Updates, CT Ct) {
		foreach (var Update in Updates) {
			// 1: 通知的外殼: { sessionId, update }; update 是投影器給的整段 JSON。
			var Params = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, SessId);
				W.WritePropertyName(AcpWire.Update);
				AcpJson.WriteRaw(W, Update);
				W.WriteEndObject();
			});
			await Out.SendNotification(AcpMethods.SessionUpdateNotification, Params, Ct).ConfigureAwait(false);
		}
	}
}
