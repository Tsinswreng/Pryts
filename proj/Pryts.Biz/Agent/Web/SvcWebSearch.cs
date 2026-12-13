namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc($$"""
按關鍵詞搜尋網頁。

*重用抓取器*: 搜尋本質上是「抓一個結果頁再解析」; 逾時、重定向、大小上限、型別檢查
全部由 {{nameof(SvcWebFetch)}} 負責, 本類只管組查詢位址與挑出結果。

*端點只有一處*: {{nameof(OptWeb.SearchEndpoint)}} 的預設值是
{{nameof(WebEndpoints.DuckDuckGoHtml)}}; 換供應商時改配置或改那一個常量。
""")]
public partial class SvcWebSearch{
	[Doc("共用的抓取器; 端點與上限都從它的選項取。")]
	public SvcWebFetch Fetch {get;set;}

	[Doc($$"""
	建立搜尋器。
	#Prm[{{nameof(Fetch)}}][共用的抓取器。]
	""")]
	public partial SvcWebSearch(SvcWebFetch Fetch);

	[Doc($$"""
	搜尋一次。
	#Prm[{{nameof(Query)}}][關鍵詞; 空白時回失敗結果。]
	#Prm[{{nameof(Limit)}}][最多回幾條; 會被夾到 `[1, OptWeb.SearchLimitMax]`。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[成功帶結果(可能為空), 失敗帶分類與訊息。]
	""")]
	public partial Task<WebSearchResult> SearchAsync(str Query, i32 Limit, CT Ct);

	[Doc("把關鍵詞接上端點; 端點已帶查詢字串時用 `&` 接。")]
	private static partial str MkSearchUrl(str Endpoint, str Query);
}
