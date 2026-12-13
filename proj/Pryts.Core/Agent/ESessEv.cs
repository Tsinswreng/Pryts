namespace Pryts.Core.Session;

using Tsinswreng.CsCore;

[Doc("會話事件的種類。事件只追加, 是所有狀態的唯一來源。")]
public enum ESessEvType{
	[Doc("會話建立時的中繼資料。")]
	SessMeta,
	[Doc("一輪開始。")]
	TurnStart,
	[Doc("一輪結束, 含停止原因。")]
	TurnEnd,
	[Doc("用戶訊息。")]
	UserMsg,
	[Doc("模型回覆(已提交)。")]
	AssistantMsg,
	[Doc("模型要求一次工具調用。")]
	ToolCall,
	[Doc("工具結果。")]
	ToolResult,
	[Doc("一次請求的用量結算。")]
	Usage,
	[Doc("上下文壓縮完成。")]
	Compact,
	[Doc("權限模式或模型選擇變更。")]
	CfgChange,
	[Doc("錯誤。")]
	Err,
	[Doc("子智能體狀態通知。")]
	Subagent,
	[Doc("本會話的待辦清單更新。")]
	Todo,
	[Doc("本輪組裝出的系統提示全文; 內容與上一輪相同時不重複記。")]
	SystemPrompt,
}
