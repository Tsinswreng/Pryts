namespace Pryts.Core.Agent;

using Pryts.Core.Session;

// 實現文件：只放 ToolEvWriter 的函數實現，聲明見 ToolEvWriter.cs。

public partial class ToolEvWriter {
	public partial ToolEvWriter(SessEvBroadcaster Broadcaster, str SessId, IAgentEvSink? Sink) {
		this.Broadcaster = Broadcaster;
		this.SessId = SessId;
		this.Sink = Sink;
	}

	public partial Task WriteEv(SessEv Ev, CT Ct) {
		// 工具寫事件用嚴格版: 追加失敗讓工具的例外路徑處理（工具契約本就要求把失敗包成 ToolOut）。
		return Broadcaster.WriteEv(SessId, Ev, Sink, Ct);
	}
}
