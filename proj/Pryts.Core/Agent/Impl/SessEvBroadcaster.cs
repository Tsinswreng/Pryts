namespace Pryts.Core.Agent;

using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
「追加即廣播」的三步門面（審查三性-1／功-2／擴-1）：存儲追加 → Hub 廣播 → 通知本輪接收端。

*為何從 {{nameof(SvcAgent)}} 拆出來*: 這三步是事件可見性的全部保證, 過去內聯在引擎裡,
工具（待辦）與壓縮器各自旁路只做第一步, 於是 Follow 訂閱者收不到、接收端也收不到。
拆成一等公民後, 引擎、{{nameof(Pryts.Core.Tools.IToolEvWriter)}} 門面、子智能體通知
全部走同一個入口, 旁路從結構上消失。
*順序即語義*: 三步的先後就是跟隨者與界面看到的順序; 先落盤再廣播, 保證訂閱者收到時
事件一定已可從日誌讀回。
""")]
public partial class SessEvBroadcaster {
	[Doc("會話事件來源; 三步的第一步。")]
	public ISessionStore Store { get; set; } = null!;

	[Doc("進程內廣播; 三步的第二步。")]
	public SessEvFollowHub Hub { get; set; } = null!;

	[Doc($$"""
	嚴格版: 追加失敗會拋。
	常規路徑（輪次進行中的事件）用它——追加失敗代表日誌壞了, 本輪該走錯誤路徑, 而不是帶著缺口繼續。
	""")]
	public partial Task WriteEv(str SessId, SessEv Ev, IAgentEvSink? Sink, CT Ct);

	[Doc($$"""
	寬容版: 追加失敗只記錯誤日誌, 不拋。
	收尾路徑（{{nameof(ESessEvType.TurnEnd)}}、錯誤事件、補齊的工具結果）用它——
	一本壞掉的日誌不該把整輪的收尾也拖垮。
	一律用 {{nameof(CancellationToken)}}.None: 走到收尾時本輪令牌多半已失效, 但事件仍必須落盤。
	""")]
	public partial Task TryWriteEv(str SessId, SessEv Ev, IAgentEvSink? Sink);

	[Doc("廣播並通知一條已落盤的事件（事件實體由呼叫方持有, 例如壓縮器剛寫入的 Compact）。")]
	public partial Task Announce(str SessId, SessEv Ev, IAgentEvSink? Sink, CT Ct);

	[Doc("通知接收端一條事件; 接收端出錯只記警告, 不讓它反過來中斷引擎。")]
	private static partial Task Notify(IAgentEvSink? Sink, SessEv Ev, CT Ct);
}
