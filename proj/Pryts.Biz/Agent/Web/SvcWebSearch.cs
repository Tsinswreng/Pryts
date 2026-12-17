namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc($$"""
按關鍵詞搜尋網頁的門面; 實際後端由 {{nameof(ISearchBackend)}} 策略提供。

*為何改成門面*: 搜尋的實現目前是解析 DuckDuckGo 的 HTML——頁面改版即壞的
脆弱路徑。後端抽象出來後, 換供應商只是裝配處換一個 {{nameof(ISearchBackend)}} 實現,
工具層與本類都不必動; 配置鍵的接法見 {{nameof(ISearchBackend)}} 的檔頭說明。
""")]
public partial class SvcWebSearch{
	[Doc("實際執行搜尋的後端策略; 預設 DuckDuckGo HTML 解析。")]
	public ISearchBackend Backend {get;set;}

	[Doc($$"""
	用共用的抓取器建立(默認後端)。
	相容既有裝配: 內部組一個 {{nameof(SearchBackendDdg)}}。
	#Prm[{{nameof(Fetch)}}][共用的抓取器。]
	""")]
	public partial SvcWebSearch(SvcWebFetch Fetch);

	[Doc($$"""
	用指定的後端策略建立。
	#Prm[{{nameof(Backend)}}][後端策略; 測試可注入假實現。]
	""")]
	public partial SvcWebSearch(ISearchBackend Backend);

	[Doc($$"""
	搜尋一次; 委託後端策略。
	#Prm[{{nameof(Query)}}][關鍵詞; 空白時回失敗結果。]
	#Prm[{{nameof(Limit)}}][最多回幾條; 後端會夾到自己的硬上限內。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[成功帶結果(可能為空), 失敗帶分類與訊息。]
	""")]
	public partial Task<WebSearchResult> SearchAsync(str Query, i32 Limit, CT Ct);
}
