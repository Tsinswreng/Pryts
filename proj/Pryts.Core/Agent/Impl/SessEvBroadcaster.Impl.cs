namespace Pryts.Core.Agent;

using Pryts.Core.Session;

// 實現文件：只放 SessEvBroadcaster 的函數實現，聲明見 SessEvBroadcaster.cs。

public partial class SessEvBroadcaster {

	public partial async Task WriteEv(str SessId, SessEv Ev, IAgentEvSink? Sink, CT Ct) {
		// 1: 先落盤。這一步失敗時事件尚未公開, 直接拋給呼叫方的錯誤路徑。
		await Store.Append(SessId, Ev, Ct);
		// 2: 落盤成功才廣播: 訂閱者收到時, 事件一定已能從日誌讀回。
		Hub.Publish(SessId, Ev);
		// 3: 最後交給本輪接收端。
		await Notify(Sink, Ev, Ct);
	}

	public partial async Task TryWriteEv(str SessId, SessEv Ev, IAgentEvSink? Sink) {
		try {
			// 收尾事件必須落盤: 用 None 而不是本輪令牌, 取消後也寫得進去。
			await Store.Append(SessId, Ev, CancellationToken.None);
		}
		catch (Exception Ex) {
			AppLog.Error(Ex, $"會話 '{SessId}' 的事件寫入失敗（{Ev.Type}）。");
			return;
		}
		Hub.Publish(SessId, Ev);
		await Notify(Sink, Ev, CancellationToken.None);
	}

	public partial async Task Announce(str SessId, SessEv Ev, IAgentEvSink? Sink, CT Ct) {
		// 事件已在別處落盤（例如壓縮器追加的 Compact）; 這裡只補後兩步。
		Hub.Publish(SessId, Ev);
		await Notify(Sink, Ev, Ct);
	}

	private static partial async Task Notify(IAgentEvSink? Sink, SessEv Ev, CT Ct) {
		if (Sink is null) {
			return;
		}
		try {
			await Sink.OnEv(Ev, Ct);
		}
		catch (Exception Ex) {
			// 接收端是引擎的旁觀者: 它拋例外不該中斷模型串流, 記警告即可。
			AppLog.Warn($"事件接收端在處理 {Ev.Type} 時拋出：{Ex.Message}");
		}
	}
}
