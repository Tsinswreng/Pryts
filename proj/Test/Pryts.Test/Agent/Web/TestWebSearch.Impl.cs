//Impl: 聲明見 TestWebSearch.cs。
namespace Pryts.Test.Agent.Web;

using Pryts.Biz.Agent.Web;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Pryts.Test.Agent.Llm;
using Tsinswreng.CsTreeTest;

public partial class TestWebTools{
	[Doc("兩條結果: 第一條是 DuckDuckGo 的跳轉鏈, 第二條是相對路徑。")]
	private const str TwoResultsHtml = """
		<div class="result results_links">
		  <h2 class="result__title">
		    <a rel="nofollow" href="//duckduckgo.com/l/?uddg=https%3A%2F%2Fexample.com%2Fa&amp;rut=abc" class="result__a">First <b>Result</b></a>
		  </h2>
		  <a class="result__snippet" href="https://example.com/a">First snippet &amp; more</a>
		</div>
		<div class="result results_links">
		  <h2 class="result__title"><a href="/relative/path" class="result__a">Second</a></h2>
		  <a class="result__snippet">Second snippet</a>
		</div>
		""";

	public partial void RegisterSearch(){
		this.AddTestCase(nameof(Search_ParsesResults_UnwrapsAndResolvesUrls), Search_ParsesResults_UnwrapsAndResolvesUrls!);
		this.AddTestCase(nameof(Search_NoResults_ExplicitMessage), Search_NoResults_ExplicitMessage!);
		this.AddTestCase(nameof(Search_LimitClamped), Search_LimitClamped!);
		this.AddTestCase(nameof(Search_Non2xx_Error), Search_Non2xx_Error!);
	}

	public partial async Task<nil> Search_ParsesResults_UnwrapsAndResolvesUrls(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/html", Body = TwoResultsHtml });

		var R = await MkSearch(Handler).SearchAsync("pryts", 10, default);

		T(R.Ok, $"搜尋不該失敗：{R.ErrMsg}");
		T(R.Hits.Count == 2, $"應有兩條結果，實際 {R.Hits.Count}");
		T(R.Hits[0].Title == "First Result", $"標題應去標籤，實際 `{R.Hits[0].Title}`");
		T(R.Hits[0].Url == "https://example.com/a", $"跳轉鏈應還原，實際 `{R.Hits[0].Url}`");
		T(R.Hits[0].Snippet == "First snippet & more", $"摘要應解實體，實際 `{R.Hits[0].Snippet}`");
		T(R.Hits[1].Url == "http://fake.local/relative/path", $"相對路徑應以結果頁為基準，實際 `{R.Hits[1].Url}`");
		return NIL;
	}

	public partial async Task<nil> Search_NoResults_ExplicitMessage(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/html", Body = "<p>沒有結果</p>" });
		var Tool = new ToolWebSearch(MkSearch(Handler));

		var Out = await Tool.Run(
			new ToolCall{ Name = WebToolNames.Search, ArgsJson = """{"query":"nothing"}""" }
			,new FakeToolCtx()
			,default
		);

		T(!Out.IsError, "沒有結果不是失敗");
		T(Out.Content.Contains("No results found"), $"應明確說沒找到，實際 `{Out.Content}`");
		return NIL;
	}

	public partial async Task<nil> Search_LimitClamped(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/html", Body = TwoResultsHtml });

		// 要求 1 條: 實作要夾到至少 1, 且只回 1 條。
		var R = await MkSearch(Handler).SearchAsync("pryts", 1, default);
		T(R.Hits.Count == 1, $"要求 1 條時應只回 1 條，實際 {R.Hits.Count}");

		// 要求 999 條: 實作要夾到上限(預設 20), 但結果只有兩條。
		Handler.Resps.Enqueue(new FakeHttpResp{ ContentType = "text/html", Body = TwoResultsHtml });
		var R2 = await MkSearch(Handler).SearchAsync("pryts", 999, default);
		T(R2.Hits.Count == 2, $"超過上限時也只回實際條數，實際 {R2.Hits.Count}");
		return NIL;
	}

	public partial async Task<nil> Search_Non2xx_Error(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{ Status = 503, Body = "unavailable" });
		var Tool = new ToolWebSearch(MkSearch(Handler));

		var Out = await Tool.Run(
			new ToolCall{ Name = WebToolNames.Search, ArgsJson = """{"query":"x"}""" }
			,new FakeToolCtx{ Perm = EPermMode.ReadOnly }
			,default
		);

		T(Out.IsError, "非 2xx 應為工具錯誤");
		T(Out.Content.Contains("503"), $"錯誤訊息應帶狀態碼，實際 `{Out.Content}`");
		return NIL;
	}

	private static partial SvcWebSearch MkSearch(FakeHttpHandler Handler){
		var Fetch = new SvcWebFetch(Handler);
		Fetch.Opt = new OptWeb{
			Timeout = TimeSpan.FromSeconds(5),
			// 端點是 `fake.local`, 不存在的名字; 放行私網才不會先卡在 DNS。
			AllowPrivate = true,
			// 端點指向假位址: 相對網址還原才有確定的基準。
			SearchEndpoint = "http://fake.local/html/",
		};
		return new SvcWebSearch(Fetch);
	}
}
