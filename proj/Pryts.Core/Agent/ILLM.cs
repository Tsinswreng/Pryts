namespace Pryts.Core.Llm;

using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc("""
一次模型請求。

*為何工具聲明與消息分開*: 各家協議都把 tools 放在請求頂層, 不隨消息帶;
而消息只有歷史與本輪輸入。分開之後, 供應商實現不必從歷史裡撈工具。
""")]
public class LlmReq{
	[Doc("模型名。")]
	public str Model {get;set;} = "";
	[Doc("消息序列, 含系統提示與歷史。")]
	public IList<LlmMsg> Msgs {get;set;} = [];
	[Doc("本次提供的工具清單。空清單表示不提供工具。")]
	public IList<ToolDef> Tools {get;set;} = [];
	[Doc("溫度; null 表示用供應商默認。")]
	public f64? Temperature {get;set;}
	[Doc("輸出上限; null 表示用供應商默認。")]
	public i32? MaxOutTokens {get;set;}
}

[Doc("""
串流中的一個片段。

*一種型別承載全部片段*: 串流是熱路徑, 每種片段一個型別只會讓接收端多一層模式匹配;
片段種類由 {{nameof(Kind)}} 決定, 各欄位的有效組合見註釋。
""")]
public class LlmChunk{
	[Doc("片段種類。")]
	public ELlmChunk Kind {get;set;}

	[Doc("Text／Thinking 的增量文字。")]
	public str? Text {get;set;}

	[Doc("ToolCallDelta 所屬的調用序號。同一序號的分片要累積成一次調用。")]
	public i32? ToolIndex {get;set;}
	[Doc("ToolCallDelta 的調用標識; 通常只在該調用的首個分片帶。")]
	public str? ToolCallId {get;set;}
	[Doc("ToolCallDelta 的函數名; 通常只在首個分片帶。")]
	public str? ToolName {get;set;}
	[Doc("ToolCallDelta 的參數分片; 要按序號拼接後才是完整 JSON。")]
	public str? ArgsDelta {get;set;}

	[Doc("Usage 的輸入 token 數。")]
	public i64? InTokens {get;set;}
	[Doc("Usage 的輸出 token 數。")]
	public i64? OutTokens {get;set;}
	[Doc("Usage 的快取命中 token 數。")]
	public i64? CacheHitTokens {get;set;}

	[Doc("Done 的停止原因, 例如 end_turn、tool_calls、max_tokens、cancelled。")]
	public str? StopReason {get;set;}
	[Doc("Error 的訊息。")]
	public str? ErrMsg {get;set;}
	[Doc("Error 是否可重試(限流、5xx、連線錯誤)。")]
	public bool? Retryable {get;set;}
}

[Doc("""
模型接入的統一接口。

*串流是唯一形態*: 非串流只是串流的一種退化, 不必兩套 API。
*不拋可預期錯誤*: 網路、限流、認證、超時、內容拒絕一律以 {{nameof(LlmChunk)}}
的 Error 片段結束, 由循環決定重試或結束; 只有呼叫方自己的程式缺陷才拋。
""")]
public interface ILLM{
	[Doc($$"""
	發一次請求並按到達順序吐片段, 以 Done 或 Error 結束。
	#Prm[{{nameof(Req)}}][請求內容。]
	#Prm[{{nameof(Ct)}}][取消; 取消時應盡快結束串流。]
	""")]
	IAsyncEnumerable<LlmChunk> Stream(LlmReq Req, CT Ct);
}
