//Impl: 聲明見 SearchBackendDdg.cs。
namespace Pryts.Biz.Agent.Web;

public partial class SearchBackendDdg{
	public partial SearchBackendDdg(SvcWebFetch Fetch){
		this.Fetch = Fetch;
	}

	public partial async Task<WebSearchResult> SearchAsync(str Query, i32 Limit, CT Ct){
		// 1: 空關鍵詞不必打網路, 直接回可操作的錯誤。
		if(str.IsNullOrWhiteSpace(Query)){
			return new WebSearchResult{
				Err = EWebErr.InvalidUrl,
				ErrMsg = "Search query must not be empty.",
			};
		}

		// 2: 抓結果頁; 失敗分類原樣往上帶。
		var Url = MkSearchUrl(Fetch.Opt.SearchEndpoint, Query);
		var Fetched = await Fetch.FetchAsync(Url, Ct).ConfigureAwait(false);
		if(!Fetched.Ok){
			return new WebSearchResult{ Err = Fetched.Err, ErrMsg = Fetched.ErrMsg };
		}

		// 3: 解析並夾條數。上限用選項裡的硬上限, 免得模型一次要幾百條。
		var Hits = DuckDuckGoHtml.ParseResults(Fetched.Page!.Text, Fetched.Page.FinalUrl);
		var Max = Math.Clamp(Limit, 1, Math.Max(1, Fetch.Opt.SearchLimitMax));
		var Result = new WebSearchResult();
		for(var I = 0; I < Hits.Count && I < Max; I++){
			Result.Hits.Add(Hits[I]);
		}
		return Result;
	}

	private static partial str MkSearchUrl(str Endpoint, str Query){
		// 端點可能已經帶了查詢字串(例如 `?kl=wt-wt`), 這時要用 `&` 接。
		var Sep = Endpoint.Contains('?') ? '&' : '?';
		return Endpoint + Sep + "q=" + Uri.EscapeDataString(Query);
	}
}
