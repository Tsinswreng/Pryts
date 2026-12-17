namespace Pryts.Core.Session;

using Pryts.Core.Infra.Json;
using Tsinswreng.CsCore;

[Doc("""
會話日誌中的一條事件。

*為何是扁平結構而不是每種事件一個類*: 扁平結構能用一份源生成 JSON 上下文序列化,
不必為多態再寫轉換器; AOT 下最省事。代價是欄位有效性要靠種類約束,
各欄位的註釋寫明哪種事件用它。
*只追加*: 任何狀態都由事件投影得出, 不另存一份。
""")]
public class SessEv : IAppSerializable{
	[Doc("事件 id, ULID 字串, 單調可排序。")]
	public str Id {get;set;} = "";
	[Doc("發生時刻, Unix 毫秒。")]
	public i64 Ts {get;set;}
	[Doc("事件種類。")]
	public ESessEvType Type {get;set;}

	[Doc("正文。UserMsg／AssistantMsg 的文字、Compact 的摘要、Err 的訊息用它。")]
	public str? Text {get;set;}
	[Doc("思考內容。AssistantMsg 用。")]
	public str? Thinking {get;set;}

	[Doc("工具調用標識。ToolCall／ToolResult 用。")]
	public str? ToolCallId {get;set;}
	[Doc("工具名。ToolCall／ToolResult 用。")]
	public str? ToolName {get;set;}
	[Doc("工具參數的原始 JSON。ToolCall 用。")]
	public str? ArgsJson {get;set;}
	[Doc("工具結果正文。ToolResult 用。")]
	public str? Result {get;set;}
	[Doc("工具是否失敗。ToolResult 用。")]
	public bool? IsError {get;set;}

	[Doc("本步使用的模型名。AssistantMsg／Usage 用。")]
	public str? Model {get;set;}
	[Doc("輸入 token 數。Usage 用。")]
	public i64? InTokens {get;set;}
	[Doc("輸出 token 數。Usage 用。")]
	public i64? OutTokens {get;set;}
	[Doc("快取命中的輸入 token 數。Usage 用。")]
	public i64? CacheHitTokens {get;set;}

	[Doc("停止原因。TurnEnd 用。")]
	public str? StopReason {get;set;}
	[Doc("錯誤訊息。Err 用。")]
	public str? ErrMsg {get;set;}
	[Doc("子智能體 id。Subagent 用。")]
	public str? SubagentId {get;set;}
	[Doc("子智能體狀態。Subagent 用。")]
	public str? SubagentState {get;set;}

	[Doc("本事件的附件(圖片等)。UserMsg 用; 檔案落在會話目錄, 事件只記引用。")]
	public IList<AttachmentRef>? Attachments {get;set;}

	[Doc("待辦清單的 JSON 陣列。Todo 用; 每項是 {text, done}。")]
	public str? TodoJson {get;set;}

	[Doc("新的工作目錄絕對路徑。CfgChange 用; 本次的變更不含 Cwd 時為 null。")]
	public str? Cwd {get;set;}
}
