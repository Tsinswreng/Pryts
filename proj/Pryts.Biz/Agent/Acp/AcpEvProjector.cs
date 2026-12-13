namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
把 Pryts 的事件投影成標準 ACP `session/update`。

*兩條路都要接*: 引擎一邊發瞬時增量 {{nameof(AgentDelta)}}(文字逐段到達),
一邊在提交後發持久事件 {{nameof(SessEv)}}(工具調用、結果、用量)。
文字只能從增量來——等提交才發等於把客戶端整輪卡住;
工具與用量只能從持久事件來——增量裡沒有這些事實。
*只發標準語義*: 不發原始供應商增量、不發界面專用資料、不把增量包成完整消息。
*每個投影器屬於一輪*: 助手消息的序號({{nameof(MessageId)}})是本輪的計數,
故投影器由 prompt 處理器每輪新建一個, 不跨輪共用。
""")]
public partial class AcpEvProjector {
	[Doc("行為設定; 目前只有上下文窗口大小會用到。")]
	public AcpServerCfg Cfg { get; set; }

	[Doc("本輪所屬會話 id; 寫進每條更新的 params。")]
	public str SessId { get; set; }

	[Doc("本輪助手消息的序號; {{nameof(EAgentDeltaKind.AssistantStart)}} 時加一。")]
	i64 _MsgSeq;

	[Doc("""
	建一個本輪用的投影器。

	#Prm[Cfg][行為設定]
	#Prm[SessId][會話 id]
	""")]
	public partial AcpEvProjector(AcpServerCfg Cfg, str SessId);

	[Doc("""
	投影一條瞬時增量。

	*回傳*: 零條或一條 update 物件 JSON; 呼叫方負責包成 `session/update` 通知。

	#Prm[Delta][引擎給的增量]
	#Rtn[update 物件 JSON 的清單; 多數情況只有一條, 空表示這條增量不上協議]
	""")]
	public partial IList<str> ProjectDelta(AgentDelta Delta);

	[Doc("""
	投影一條持久事件。

	*回傳*: 零條或多條 update 物件 JSON。目前一條事件最多對應一條更新。

	#Prm[Ev][引擎提交的事件]
	#Rtn[update 物件 JSON 的清單]
	""")]
	public partial IList<str> ProjectEv(SessEv Ev);

	[Doc("""
	開始一條新的助手消息: 序號加一, 之後的增量都掛在這個 id 下。

	*為何要顯式一個 id*: 協議允許客戶端按 `messageId` 把增量歸成同一條消息;
	同一次回覆的文字與思考會共用它, 換一條消息才換 id。
	""")]
	partial void BeginMessage();

	[Doc("""
	當前這條助手消息的 id。

	#Rtn[本輪內穩定、換消息就變的字串]
	""")]
	private partial str CurMessageId();

	[Doc("""
	成形一條內容增量。

	#Prm[UpdateKind][{{nameof(AcpUpdateKinds.AgentMessageChunk)}} 或 {{nameof(AcpUpdateKinds.AgentThoughtChunk)}}]
	#Prm[Text][增量文字]
	#Rtn[update 物件 JSON]
	""")]
	private partial str Chunk(str UpdateKind, str Text);

	[Doc("""
	投影一次工具調用(模型剛要求、尚未有結果)。

	#Prm[Ev][{{nameof(ESessEvType.ToolCall)}} 事件]
	#Rtn[update 物件 JSON 的清單]
	""")]
	private partial IList<str> ProjectToolCall(SessEv Ev);

	[Doc("""
	投影一次工具結果。

	#Prm[Ev][{{nameof(ESessEvType.ToolResult)}} 事件]
	#Rtn[update 物件 JSON 的清單]
	""")]
	private partial IList<str> ProjectToolResult(SessEv Ev);

	[Doc("""
	在目前位置寫一個「文字內容」的工具內容塊。

	#Prm[W][目標寫入器]
	#Prm[Text][文字]
	""")]
	private static partial void WriteTextContent(System.Text.Json.Utf8JsonWriter W, str Text);

	[Doc("""
	投影一次用量結算。

	#Prm[Ev][{{nameof(ESessEvType.Usage)}} 事件]
	#Rtn[update 物件 JSON 的清單]
	""")]
	private partial IList<str> ProjectUsage(SessEv Ev);
}
