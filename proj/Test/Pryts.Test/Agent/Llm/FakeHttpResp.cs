namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsCore;

[Doc("""
假 HTTP 處理器要回放的一條響應。

*為何不是直接給 `HttpResponseMessage`*: 處理器只能送回一次, 而串流中斷與阻塞要靠
一個「會中途出事」的內容流來模擬; 用這個型別把三種情形(正常串流、非 200、直接拋例外)收成一個腳本。
""")]
public class FakeHttpResp{
	[Doc("HTTP 狀態碼; 預設 200。")]
	public i32 Status {get;set;} = 200;

	[Doc("響應體; 用 `ContentStream` 時忽略。")]
	public str Body {get;set;} = "";

	[Doc("內容型別; 串流固定 `text/event-stream`。")]
	public str ContentType {get;set;} = "text/event-stream";

	[Doc("送出響應前直接拋出的例外; 用來模擬連線失敗。")]
	public Exception? Throw {get;set;}

	[Doc("自訂的響應內容流; 非空時優先於 `Body`, 用來模擬串流中斷與阻塞。")]
	public Stream? ContentStream {get;set;}

	[Doc("重定向的 Location; 3xx 時用, 可為相對路徑。")]
	public str? Location {get;set;}
}
