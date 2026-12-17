namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(ISearchBackend)}} 的默認實現: 抓 DuckDuckGo 的 HTML 結果頁再解析。

*為何解析 HTML 而不是官方 API*: 這條路不需要金鑰, 也不必申請配額;
代價是版面對齊要靠測試固定住, 選擇器字樣收在 {{nameof(DuckDuckGoHtml)}}。

*維護約定*: DuckDuckGo 的結果頁面版一改, 只需改解析那一個檔(以及它的測試),
本類與工具層都不必動。
""")]
public partial class SearchBackendDdg : ISearchBackend{
	[Doc("共用的抓取器; 端點與上限都從它的選項取。")]
	public SvcWebFetch Fetch {get;set;}

	[Doc($$"""
	建立後端。
	#Prm[{{nameof(Fetch)}}][共用的抓取器。]
	""")]
	public partial SearchBackendDdg(SvcWebFetch Fetch);

	[Doc("搜尋一次: 組查詢位址、抓頁、解析、夾條數。")]
	public partial Task<WebSearchResult> SearchAsync(str Query, i32 Limit, CT Ct);

	[Doc("把關鍵詞接上端點; 端點已帶查詢字串時用 `&` 接。")]
	private static partial str MkSearchUrl(str Endpoint, str Query);
}
