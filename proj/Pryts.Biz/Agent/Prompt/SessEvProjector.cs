namespace Pryts.Biz.Agent.Prompt;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
把會話事件投影成模型歷史。

*為何要獨立成一個東西*: {{nameof(Pryts.Core.Agent.IPromptBuilder.BuildHistory)}} 與壓縮器都要
「事件清單 → 訊息清單」這一步; 若各寫一遍, 兩邊對壓縮邊界與工具調用的處理遲早不一致。

*投影規則*（與事件寫入順序一一對應）:
1. {{nameof(ESessEvType.UserMsg)}} → 一條 User 訊息; 若有附件則按引用讀回成圖片。
2. {{nameof(ESessEvType.AssistantMsg)}} → 一條 Assistant 訊息; 其後緊跟的
{{nameof(ESessEvType.ToolCall)}} 全部掛到這條訊息的 ToolCalls 上。
3. {{nameof(ESessEvType.ToolResult)}} → 一條 Tool 訊息, 以 ToolCallId 對回調用。
4. {{nameof(ESessEvType.Compact)}} → 清空前文, 以摘要作為新的起點;
這正是「壓縮後用摘要替代更早的歷史」的落地方式。
5. 其餘事件(TurnStart／TurnEnd／Usage／Err／CfgChange／SessMeta／Subagent／SystemPrompt)
不是模型可見內容, 投影時略過; 其中 Err 帶的中斷正文因此不會被送回模型。
SystemPrompt 特別要略過: 系統提示每輪由 BuildSystem 重新組出, 投影進歷史會變成兩份。

*為何要異步*: 附件內容在磁碟上, 投影時必須讀回; 讀不到就直接拋, 不靜默丟圖。
""")]
public static partial class SessEvProjector {
	[Doc($$"""
	把事件序列投影成模型訊息。
	#Prm[{{nameof(Evs)}}][按寫入順序排好的事件。]
	#Prm[{{nameof(Store)}}][附件讀回首爾; 投影不自己拼路徑。]
	#Prm[{{nameof(SessId)}}][所屬會話; 附件按它定位。]
	#Rtn[可直接接在系統提示之後送給模型的訊息清單。]
	#Throw[{{nameof(System.IO.FileNotFoundException)}}][事件引用的附件檔案缺失時。]
	""")]
	public static partial Task<IList<LlmMsg>> Project(
		IList<SessEv> Evs, ISessionStore Store, str SessId, CT Ct
	);

	[Doc($$"""
	把訊息清單渲染成純文字, 供摘要器閱讀。

	*為何不直接把 LlmMsg 丟給模型*: 摘要請求只需要文字與角色標記,
	工具調用的結構在這裡反而讓提示詞變長; 渲染一次能把所有欄位攤平成模型讀得懂的形狀。
	#Prm[{{nameof(Msgs)}}][要渲染的訊息。]
	#Prm[{{nameof(MaxChars)}}][渲染結果的字元上限; 超出時保留開頭三分之一與結尾, 中段以省略標記取代。]
	#Note[保留開頭是因為投影後的第一條訊息是上一次的摘要; 只留結尾會讓每次壓縮都丟掉更早的事實。]
	""")]
	public static partial str RenderForSummary(IList<LlmMsg> Msgs, i32 MaxChars);

	[Doc($$"""
	取字串開頭 {{nameof(Len)}} 個字元; 不切開代理對(emoji 等)。
	#Prm[{{nameof(S)}}][來源字串。]
	#Prm[{{nameof(Len)}}][要保留的字元數。]
	""")]
	public static partial str SafeHead(str S, i32 Len);

	[Doc($$"""
	取字串結尾 {{nameof(Len)}} 個字元; 不切開代理對。
	#Prm[{{nameof(S)}}][來源字串。]
	#Prm[{{nameof(Len)}}][要保留的字元數。]
	""")]
	public static partial str SafeTail(str S, i32 Len);
}
