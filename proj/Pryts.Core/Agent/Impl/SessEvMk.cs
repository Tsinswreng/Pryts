namespace Pryts.Core.Session;

using Pryts.Core.Agent;
using Pryts.Core.Infra.Json;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
會話事件的工廠：集中「事件長什麼樣」這件事。

*為何不讓呼叫方各自 new*: 事件的欄位有效性靠種類約束（見 {{nameof(SessEv)}} 的註釋），
每個寫入點自己挑欄位，遲早出現「同一種事件在兩處欄位不一樣」的日誌。
工廠把每種事件的欄位組合收在唯一一處，投影端就只需要認這一套。

*為何 id 在此產生*: 事件 id 一律是 ULID（單調可排序），寫入端不必各自記得怎麼造。
""")]
public static partial class SessEvMk {

	[Doc("造一個新的事件 id（ULID 字串）。")]
	public static partial str NewId();

	[Doc("造一條只帶種類與時間的空事件；其餘欄位由各具名工廠填。")]
	public static partial SessEv Mk(ESessEvType Type);

	[Doc("一輪開始。")]
	public static partial SessEv TurnStart();

	[Doc($$"""
	一輪結束。
	#Prm[{{nameof(StopReason)}}][停止原因；取值見 SvcStopReason。]
	""")]
	public static partial SessEv TurnEnd(str StopReason);

	[Doc($$"""
	用戶訊息。
	#Prm[{{nameof(Text)}}][文字；可為空。]
	""")]
	public static partial SessEv UserMsg(str? Text);

	[Doc($$"""
	模型回覆（已提交）。
	#Prm[{{nameof(Text)}}][正文。]
	#Prm[{{nameof(Thinking)}}][思考內容；null 表示沒有或不再回放。]
	#Prm[{{nameof(Model)}}][產生這條回覆的模型名。]
	""")]
	public static partial SessEv AssistantMsg(str? Text, str? Thinking, str? Model);

	[Doc($$"""
	模型要求的一次工具調用。
	#Prm[{{nameof(Call)}}][模型給的調用；參數原樣入日誌。]
	""")]
	public static partial SessEv ToolCallEv(ToolCall Call);

	[Doc($$"""
	一次工具調用的結果；失敗也照樣記，不進錯誤通道。
	#Prm[{{nameof(Call)}}][對應的調用。]
	#Prm[{{nameof(Out)}}][要回填給模型的結果。]
	""")]
	public static partial SessEv ToolResultEv(ToolCall Call, ToolOut Out);

	[Doc($$"""
	一次請求的用量結算。
	#Prm[{{nameof(Model)}}][該次請求用的模型。]
	#Prm[{{nameof(InTokens)}}][輸入 token 數；未知時為 null。]
	#Prm[{{nameof(OutTokens)}}][輸出 token 數；未知時為 null。]
	#Prm[{{nameof(CacheHitTokens)}}][快取命中的輸入 token 數；未知時為 null。]
	""")]
	public static partial SessEv UsageEv(str? Model, i64? InTokens, i64? OutTokens, i64? CacheHitTokens);

	[Doc($$"""
	上下文壓縮完成；摘要正文即壓縮後歷史的起點。
	#Prm[{{nameof(Summary)}}][摘要正文。]
	""")]
	public static partial SessEv CompactEv(str Summary);

	[Doc($$"""
	本輪實際送出的系統提示全文。
	*為何要記*: 系統提示決定模型看得到什麼(工具、說明檔、技能), 但它原本只存在於請求裡;
	事後要回答「當時模型到底看到什麼」就只能靠這條事件。
	*去重*: 同會話內容與上一次相同時不重複寫, 見 {{nameof(SvcAgent)}}。
	#Prm[{{nameof(Text)}}][系統提示全文。]
	""")]
	public static partial SessEv SystemPromptEv(str Text);

	[Doc($$"""
	錯誤。
	#Prm[{{nameof(ErrMsg)}}][人能讀懂的錯誤訊息。]
	#Prm[{{nameof(PartialText)}}][中斷前已產生的正文；取消時用來把未提交的內容留在日誌裡。]
	""")]
	public static partial SessEv ErrEv(str ErrMsg, str? PartialText = null);

	[Doc($$"""
	建立會話時的首條事件；中繼資料以 JSON 放在 {{nameof(SessEv.ArgsJson)}}，投影端不必猜格式。
	#Prm[{{nameof(Meta)}}][會話中繼資料。]
	""")]
	public static partial SessEv SessMetaEv(SessMeta Meta);

	[Doc($$"""
	配置變更（權限模式、模型或工作目錄）。
	#Prm[{{nameof(PermMode)}}][新的權限模式；null 表示本次沒改。]
	#Prm[{{nameof(Model)}}][新的會話模型；null 表示本次沒改。]
	#Prm[{{nameof(Cwd)}}][新的工作目錄；null 表示本次沒改。]
	""")]
	public static partial SessEv CfgChangeEv(EPermMode? PermMode, str? Model, str? Cwd = null);

	[Doc($$"""
	子智能體狀態通知（審查需-2）。
	#Prm[{{nameof(ChildId)}}][子會話 id。]
	#Prm[{{nameof(State)}}][狀態; 目前用引擎的停止原因字串, 建立時爲 running。]
	#Prm[{{nameof(Summary)}}][一句摘要; 建立時帶任務首行, 完成時帶停止原因說明。]
	""")]
	public static partial SessEv SubagentEv(str ChildId, str State, str Summary);
}
