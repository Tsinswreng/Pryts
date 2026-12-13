//Impl: 聲明見 FakeHttpHandler.cs。
namespace Pryts.Test.Agent.Llm;

using System.Net;
using System.Net.Http.Headers;
using System.Text;

public partial class FakeHttpHandler{
	protected override partial async Task<HttpResponseMessage> SendAsync(HttpRequestMessage Req, CT Ct){
		// 1: 先把請求記下來。請求本身在呼叫方 using 之後就不能再碰, 故只留純值。
		var Body = Req.Content is null ? "" : await Req.Content.ReadAsStringAsync(Ct).ConfigureAwait(false);
		ReqBodies.Add(Body);
		ReqUris.Add(Req.RequestUri?.ToString() ?? "");
		AuthHeaders.Add(Req.Headers.Authorization?.ToString() ?? "");
		UserAgents.Add(Req.Headers.UserAgent.ToString());

		// 2: 腳本必須對得上; 對不上就是重試次數與預期不符, 直接讓用例失敗。
		if(Resps.Count == 0){
			throw new InvalidOperationException(
				"fake handler received an unexpected request: the script has no response left"
				+ $"; bodies so far: {ReqBodies.Count}"
			);
		}
		var Script = Resps.Dequeue();
		if(Script.Throw is not null){
			throw Script.Throw;
		}

		// 3: 正常響應。串流中斷與阻塞都靠自訂內容流模擬。
		var Resp = new HttpResponseMessage((HttpStatusCode)Script.Status);
		if(Script.ContentStream is not null){
			Resp.Content = new StreamContent(Script.ContentStream);
		} else {
			Resp.Content = new StringContent(Script.Body, Encoding.UTF8);
		}
		// 用 Parse 而不是構造子: 內容型別可能帶 charset 參數, 構造子只收裸型別。
		// 空字串代表「伺服器沒給 Content-Type」, 此時不能設, 由呼叫方當 NotText 處理。
		if(!str.IsNullOrWhiteSpace(Script.ContentType)){
			Resp.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(Script.ContentType);
		} else {
			// StringContent 預設帶 `text/plain`; 明確清掉才能模擬「伺服器沒給 Content-Type」。
			Resp.Content.Headers.ContentType = null;
		}
		if(!str.IsNullOrWhiteSpace(Script.Location)){
			// 相對 Location 也照收: 抓取器要驗證「以當前位址為基準還原」。
			Resp.Headers.Location = new Uri(Script.Location!, UriKind.RelativeOrAbsolute);
		}
		return Resp;
	}
}
