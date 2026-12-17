namespace Pryts.Core.Agent;

using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(Pryts.Core.Tools.IToolEvWriter)}} 的引擎實現：把工具的事件寫入綁定到「本會話＋本輪接收端」。

*為何每次工具批次新建一個*: 接收端屬於「正在跑的這一輪」; 工具拿到的門面由引擎在批次開跑時
注入, 輪結束即失效, 工具側不可能拿到過期的接收端。
""")]
public partial class ToolEvWriter : Pryts.Core.Tools.IToolEvWriter {
	[Doc("三步門面; 廣播語義的唯一來源。")]
	public SessEvBroadcaster Broadcaster { get; set; } = null!;

	[Doc("目標會話 id。")]
	public str SessId { get; set; } = "";

	[Doc("本輪的事件接收端; 可為 null（沒有接收端時仍有廣播與落盤）。")]
	public IAgentEvSink? Sink { get; set; }

	[Doc("以三件綁定資訊建構。")]
	public partial ToolEvWriter(SessEvBroadcaster Broadcaster, str SessId, IAgentEvSink? Sink);

	[Doc("寫入一條事件: 追加、廣播、通知, 三步由門面保證。")]
	public partial Task WriteEv(SessEv Ev, CT Ct);
}
