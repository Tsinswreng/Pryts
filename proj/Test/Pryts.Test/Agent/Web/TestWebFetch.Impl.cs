//Impl: 聲明見 TestWebFetch.cs。
namespace Pryts.Test.Agent.Web;

using System.Net;
using System.Net.Http;
using System.Text;
using Pryts.Biz.Agent.Web;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Pryts.Test.Agent.Llm;
using Tsinswreng.CsTreeTest;

public partial class TestWebTools{
	[Doc("範例頁面: 同時含標題、粗體、實體、連結與 script／style。")]
	private const str SampleHtml = """
		<html><head><title>T</title><style>.x{color:red}</style></head>
		<body><h1>標題</h1><p>Hello <b>world</b> &amp; <a href="https://example.com/x">連結</a></p>
		<script>bad()</script></body></html>
		""";

	public partial void RegisterFetch(){
		this.AddTestCase(nameof(Fetch_Html_ConvertsToText), Fetch_Html_ConvertsToText!);
		this.AddTestCase(nameof(Fetch_FollowsRedirect_FinalUrl), Fetch_FollowsRedirect_FinalUrl!);
		this.AddTestCase(nameof(Fetch_Non2xx_HttpStatus), Fetch_Non2xx_HttpStatus!);
		this.AddTestCase(nameof(Fetch_NonText_NotText), Fetch_NonText_NotText!);
		this.AddTestCase(nameof(Fetch_Json_Allowed_RawText), Fetch_Json_Allowed_RawText!);
		this.AddTestCase(nameof(Fetch_MissingContentType_NotText), Fetch_MissingContentType_NotText!);
		this.AddTestCase(nameof(Fetch_TooLarge_TooLarge), Fetch_TooLarge_TooLarge!);
		this.AddTestCase(nameof(Fetch_Timeout_Timeout), Fetch_Timeout_Timeout!);
		this.AddTestCase(nameof(Fetch_Dns_Dns), Fetch_Dns_Dns!);
		this.AddTestCase(nameof(Fetch_InvalidUrl), Fetch_InvalidUrl!);
		this.AddTestCase(nameof(Tool_ReadOnly_Allowed), Tool_ReadOnly_Allowed!);
		this.AddTestCase(nameof(Tool_MissingUrl_ArgErr), Tool_MissingUrl_ArgErr!);
		this.AddTestCase(nameof(Fetch_PrivateAddress_Rejected), Fetch_PrivateAddress_Rejected!);
		this.AddTestCase(nameof(Fetch_RedirectToPrivate_Rejected), Fetch_RedirectToPrivate_Rejected!);
		this.AddTestCase(nameof(Fetch_PrivateAllowed_WhenConfigured), Fetch_PrivateAllowed_WhenConfigured!);
		this.AddTestCase(nameof(Ssrf_IsBlockedAddress_Ranges), Ssrf_IsBlockedAddress_Ranges!);
		this.AddTestCase(nameof(Fetch_Gbk_Decoded), Fetch_Gbk_Decoded!);
	}

	public partial async Task<nil> Fetch_Html_ConvertsToText(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentType = "text/html; charset=utf-8",
			Body = SampleHtml,
		});
		var Tool = new ToolWebFetch(MkSvc(Handler));

		var Out = await Tool.Run(
			new ToolCall{ Name = WebToolNames.Fetch, ArgsJson = """{"url":"http://fake.local/page"}""" }
			,new FakeToolCtx()
			,default
		);

		T(!Out.IsError, $"抓取不該失敗：{Out.Content}");
		T(Out.Content.Contains("[url] http://fake.local/page"), $"應附最終位址：{Out.Content}");
		T(Out.Content.Contains("[status] 200"), "應附狀態碼");
		T(Out.Content.Contains("[content-type] text/html"), "應附內容型別");
		T(Out.Content.Contains("標題"), "應保留標題文字");
		T(Out.Content.Contains("Hello world & 連結 (https://example.com/x)"), $"應保留段落並展開連結：{Out.Content}");
		T(!Out.Content.Contains("bad()"), "script 內容必須丟棄");
		T(!Out.Content.Contains("color:red"), "style 內容必須丟棄");
		T(Handler.UserAgents[0].StartsWith("Pryts/", StringComparison.Ordinal), $"必須帶 User-Agent：{Handler.UserAgents[0]}");
		return NIL;
	}

	public partial async Task<nil> Fetch_FollowsRedirect_FinalUrl(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ Status = 302, Location = "/next" });
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/html", Body = "<p>ok</p>" });
		var Svc = MkSvc(Handler);

		var R = await Svc.FetchAsync("http://fake.local/start", default);

		T(R.Ok, $"應跟隨重定向：{R.ErrMsg}");
		T(R.Page!.FinalUrl == "http://fake.local/next", $"最終位址應為 /next，實際 {R.Page.FinalUrl}");
		T(R.Page.Status == 200, $"最終狀態碼應為 200，實際 {R.Page.Status}");
		T(Handler.ReqUris.Count == 2, $"應發兩次請求，實際 {Handler.ReqUris.Count} 次");
		return NIL;
	}

	public partial async Task<nil> Fetch_Non2xx_HttpStatus(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ Status = 404, Body = "missing" });

		var R = await MkSvc(Handler).FetchAsync("http://fake.local/gone", default);

		T(!R.Ok, "404 不該當成功");
		T(R.Err == EWebErr.HttpStatus, $"分類應為 HttpStatus，實際 {R.Err}");
		T(R.ErrMsg?.Contains("404") == true, $"訊息應帶狀態碼，實際 {R.ErrMsg}");
		return NIL;
	}

	public partial async Task<nil> Fetch_NonText_NotText(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "image/png", Body = "\u0089PNG" });

		var R = await MkSvc(Handler).FetchAsync("http://fake.local/img", default);

		T(!R.Ok, "二進位型別不該當成功");
		T(R.Err == EWebErr.NotText, $"分類應為 NotText，實際 {R.Err}");
		return NIL;
	}

	public partial async Task<nil> Fetch_Json_Allowed_RawText(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentType = "application/json",
			Body = """{"a":"<b>"}""",
		});
		var Tool = new ToolWebFetch(MkSvc(Handler));

		var Out = await Tool.Run(
			new ToolCall{ Name = WebToolNames.Fetch, ArgsJson = """{"url":"http://fake.local/api"}""" }
			,new FakeToolCtx()
			,default
		);

		T(!Out.IsError, $"JSON 應被允許：{Out.Content}");
		// JSON 的內文可能含 `<`, 不能當 HTML 解析掉。
		T(Out.Content.Contains("""{"a":"<b>"}"""), $"JSON 應原樣返回，實際 {Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Fetch_MissingContentType_NotText(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "", Body = "no type" });

		var R = await MkSvc(Handler).FetchAsync("http://fake.local/notype", default);

		T(!R.Ok, "缺 Content-Type 不該當成功");
		T(R.Err == EWebErr.NotText, $"分類應為 NotText，實際 {R.Err}");
		return NIL;
	}

	public partial async Task<nil> Fetch_TooLarge_TooLarge(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentType = "text/plain",
			Body = new str('a', 200),
		});

		var R = await MkSvc(Handler, new OptWeb{ MaxBytes = 16 }).FetchAsync("http://fake.local/big", default);

		T(!R.Ok, "超限不該當成功");
		T(R.Err == EWebErr.TooLarge, $"分類應為 TooLarge，實際 {R.Err}");
		return NIL;
	}

	public partial async Task<nil> Fetch_Timeout_Timeout(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		// 永遠不來資料; 只有逾時能讓它結束。
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentType = "text/html",
			ContentStream = new FakeStream{ Block = true },
		});

		var R = await MkSvc(Handler, new OptWeb{ Timeout = TimeSpan.FromMilliseconds(100) })
			.FetchAsync("http://fake.local/slow", default);

		T(!R.Ok, "逾時不該當成功");
		T(R.Err == EWebErr.Timeout, $"分類應為 Timeout，實際 {R.Err}");
		return NIL;
	}

	public partial async Task<nil> Fetch_Dns_Dns(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Throw = new HttpRequestException(HttpRequestError.NameResolutionError, "dns boom"),
		});

		var R = await MkSvc(Handler).FetchAsync("http://no-such-host.invalid/", default);

		T(!R.Ok, "DNS 失敗不該當成功");
		T(R.Err == EWebErr.Dns, $"分類應為 Dns，實際 {R.Err}");
		return NIL;
	}

	public partial async Task<nil> Fetch_InvalidUrl(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();

		var R = await MkSvc(Handler).FetchAsync("not a url", default);

		T(!R.Ok, "非法位址不該當成功");
		T(R.Err == EWebErr.InvalidUrl, $"分類應為 InvalidUrl，實際 {R.Err}");
		T(Handler.ReqBodies.Count == 0, "非法位址不該發出請求");
		return NIL;
	}

	public partial async Task<nil> Tool_ReadOnly_Allowed(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/html", Body = "<p>ok</p>" });
		var Tool = new ToolWebFetch(MkSvc(Handler));
		var Ctx = new FakeToolCtx{ Perm = EPermMode.ReadOnly };

		var Out = await Tool.Run(
			new ToolCall{ Name = WebToolNames.Fetch, ArgsJson = """{"url":"http://fake.local/ro"}""" }
			,Ctx
			,default
		);

		T(!Out.IsError, $"只讀模式應放行 web_fetch：{Out.Content}");
		T(Out.Content.Contains("ok"), "應回頁面正文");
		return NIL;
	}

	public partial async Task<nil> Fetch_PrivateAddress_Rejected(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();

		var R = await MkSvc(Handler, null, false).FetchAsync("http://127.0.0.1/", default);

		T(!R.Ok, "私網位址不該當成功");
		T(R.Err == EWebErr.ForbiddenAddress, $"分類應為 ForbiddenAddress，實際 {R.Err}");
		T(R.ErrMsg.Contains("private", StringComparison.OrdinalIgnoreCase), $"訊息應說明原因：{R.ErrMsg}");
		return NIL;
	}

	public partial async Task<nil> Fetch_RedirectToPrivate_Rejected(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		// 第一跳是公開位址(不連真網路, 由假處理器回應), 第二跳才跳進私網。
		Handler.Resps.Enqueue(new FakeHttpResp{
			Status = (int)HttpStatusCode.Redirect,
			Location = "http://10.1.2.3/secret",
		});

		var R = await MkSvc(Handler, null, false).FetchAsync("http://93.184.216.34/", default);

		T(!R.Ok, "重定向到私網不該當成功");
		T(R.Err == EWebErr.ForbiddenAddress, $"分類應為 ForbiddenAddress，實際 {R.Err}");
		return NIL;
	}

	public partial async Task<nil> Fetch_PrivateAllowed_WhenConfigured(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/plain", Body = "loopback ok" });

		var R = await MkSvc(Handler, null, true).FetchAsync("http://127.0.0.1/", default);

		T(R.Ok, $"允許私網時應成功，實際 {R.Err}: {R.ErrMsg}");
		T(R.Page!.Text.Contains("loopback ok", StringComparison.Ordinal), "應回頁面正文");
		return NIL;
	}

	public partial async Task<nil> Ssrf_IsBlockedAddress_Ranges(obj? O){
		var T = Assert.IsTrue;
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("127.0.0.1")), "127/8 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("10.1.2.3")), "10/8 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("172.16.0.1")), "172.16/12 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("172.31.255.255")), "172.16/12 上界應被擋");
		T(!SvcWebFetch.IsBlockedAddress(IPAddress.Parse("172.32.0.1")), "172.32 不在 172.16/12");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("192.168.1.1")), "192.168/16 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("169.254.1.1")), "169.254/16 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("0.0.0.0")), "0.0.0.0 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("100.64.0.1")), "100.64/10 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.IPv6Loopback), "::1 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("fc00::1")), "fc00::/7 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("fd12:3456::1")), "fd00::/8 應被擋");
		T(SvcWebFetch.IsBlockedAddress(IPAddress.Parse("fe80::1")), "fe80::/10 應被擋");
		T(!SvcWebFetch.IsBlockedAddress(IPAddress.Parse("8.8.8.8")), "公網 IPv4 不該被擋");
		T(
			!SvcWebFetch.IsBlockedAddress(IPAddress.Parse("2606:4700:4700::1111")),
			"公網 IPv6 不該被擋"
		);
		return NIL;
	}

	public partial async Task<nil> Fetch_Gbk_Decoded(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		// 先建抓取器: 它的靜態建構子會註冊 code page provider, 之後才取得 gbk 編碼器。
		var Svc = MkSvc(Handler);
		var Gbk = Encoding.GetEncoding("gbk");
		var Html = "<html><body><p>中文測試：編碼正確</p></body></html>";
		var Bytes = Gbk.GetBytes(Html);
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentType = "text/html; charset=gbk",
			ContentStream = new MemoryStream(Bytes),
		});

		var R = await Svc.FetchAsync("http://fake.local/gbk", default);

		T(R.Ok, $"GBK 頁面應成功，實際 {R.Err}: {R.ErrMsg}");
		T(
			R.Page!.Text.Contains("中文測試", StringComparison.Ordinal),
			$"應正確解碼 GBK，實際 `{R.Page.Text}`"
		);
		return NIL;
	}

	public partial async Task<nil> Tool_MissingUrl_ArgErr(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		var Tool = new ToolWebFetch(MkSvc(Handler));

		var Out = await Tool.Run(new ToolCall{ Name = WebToolNames.Fetch, ArgsJson = "{}" }, new FakeToolCtx(), default);

		T(Out.IsError, "缺參數應為工具錯誤");
		T(Out.Content.Contains("url"), $"錯誤訊息應指出參數名：{Out.Content}");
		return NIL;
	}

	private static partial SvcWebFetch MkSvc(
		FakeHttpHandler Handler, OptWeb? Opt, bool AllowPrivate = true
	){
		var Svc = new SvcWebFetch(Handler);
		Svc.Opt = Opt ?? new OptWeb{ Timeout = TimeSpan.FromSeconds(5) };
		// 這些用例全部走假處理器, 主機名是 `fake.local` 這種不存在的名字;
		// 預設放行私網才不會先卡在 DNS。SSRF 用例自己傳 false。
		Svc.Opt.AllowPrivate = AllowPrivate;
		return Svc;
	}
}
