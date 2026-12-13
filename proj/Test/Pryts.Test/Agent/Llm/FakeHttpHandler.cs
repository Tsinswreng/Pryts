namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsCore;

[Doc("""
假的 HTTP 處理器: 按腳本回放響應, 並記下收到的請求。

*為何不用真網路*: 限流、5xx、串流中斷、取消與超時在真供應商上無法穩定製造;
用假處理器才能精確安排每一個位元組。
*腳本用盡即拋*: 多出來的請求代表「不該重試時重試了」, 讓它立刻失敗比默默回放更有用。
""")]
public partial class FakeHttpHandler : HttpMessageHandler{
	[Doc("按到達順序回放的響應; 用完即止。")]
	public Queue<FakeHttpResp> Resps {get;set;} = new();

	[Doc("收到的請求體 JSON, 按到達順序。")]
	public IList<str> ReqBodies {get;} = [];

	[Doc("收到的請求位址, 按到達順序。")]
	public IList<str> ReqUris {get;} = [];

	[Doc("收到的認證頭, 按到達順序; 沒帶時為空串。")]
	public IList<str> AuthHeaders {get;} = [];

	[Doc("收到的 User-Agent, 按到達順序; 沒帶時為空串。")]
	public IList<str> UserAgents {get;} = [];

	[Doc("收一次請求並回一條腳本響應。")]
	protected override partial Task<HttpResponseMessage> SendAsync(HttpRequestMessage Req, CT Ct);
}
