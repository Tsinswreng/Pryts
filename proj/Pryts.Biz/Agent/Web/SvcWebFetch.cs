namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc($$"""
按網址取回頁面正文。

*為何是服務而不是工具*: 抓取只做「發請求、跟重定向、限大小、拿原始正文」;
要不要轉純文本、輸出怎麼排版是工具的事。搜尋工具也重用同一個抓取器,
失敗分類就只寫一份。

*跟隨重定向自己來*: HttpClient 預設會跟, 但那樣就拿不到「跳了幾次、最終位址是哪個」;
本類的 handler 關掉自動跟隨, 由本類逐跳處理並限制跳數。

*大小上限*: 邊讀邊計, 超過 {{nameof(OptWeb.MaxBytes)}} 即以 {{nameof(EWebErr.TooLarge)}} 失敗,
不會把整份大檔讀進記憶體才判斷。
""")]
public partial class SvcWebFetch : IDisposable{
	[Doc("共用的 HttpClient。HttpClient 設計成可重用, 每次 new 會耗盡通訊埠。")]
	public HttpClient Http {get;set;}

	[Doc("逾時、大小、UA、重定向上限。")]
	public OptWeb Opt {get;set;} = new();

	[Doc("建立抓取器; 內部關閉自動重定向並自行處理逾時。")]
	public partial SvcWebFetch();

	[Doc($$"""
	建立抓取器, 並用指定的 HTTP 處理器發請求。
	#Prm[{{nameof(Handler)}}][HTTP 處理器; 測試用假的處理器回放頁面。]
	""")]
	public partial SvcWebFetch(HttpMessageHandler Handler);

	[Doc($$"""
	抓一個網址。
	#Prm[{{nameof(Url)}}][絕對的 http／https 網址。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[成功帶頁面, 失敗帶分類與訊息; 不拋可預期的網路錯誤。]
	""")]
	public partial Task<WebFetchResult> FetchAsync(str Url, CT Ct);

	[Doc("釋放內部建立的 HttpClient。")]
	public partial void Dispose();

	[Doc("造一個失敗結果。")]
	private static partial WebFetchResult MkErr(EWebErr Kind, str Msg);

	[Doc("媒體型別是否在允許清單內(`text/html`、`text/plain`)。")]
	private static partial bool IsTextMediaType(str MediaType);

	[Doc("按 charset 取解碼器; 不認得或沒給時退回 UTF-8。")]
	private static partial System.Text.Encoding MkEncoding(str? Charset);

	[Doc("把底層網路例外歸類。")]
	private static partial EWebErr ClassifyNet(HttpRequestException Ex);
}
