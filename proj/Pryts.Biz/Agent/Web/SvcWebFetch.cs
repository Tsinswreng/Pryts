namespace Pryts.Biz.Agent.Web;

using System.Net;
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

	[Doc("""
	檢查目標網址是否指向私網、迴環、連結本地或保留位址(SSRF 防護)。

	*每一跳都要檢查*: 只檢查使用者給的原始網址不夠——公開網址可以 302 到 `127.0.0.1`。
	故本方法在重定向迴圈的每一圈都呼叫一次, 並重新做 DNS 解析。
	*DNS rebinding*: 解析與連線之間仍有時間差, 但本層沒有能力釘住 IP;
	能擋掉「直接寫私網位址」與「重定向到私網」這兩類最常見的濫用, 其餘靠部署環境的網路隔離。
	#Prm[Url][目前的目標網址。]
	#Rtn[被擋時回帶分類的失敗結果; 放行時為 null。]
	""")]
	private partial Task<WebFetchResult?> CheckTargetAsync(Uri Url, CT Ct);

	[Doc("""
	位址是否屬於私網／迴環／連結本地／保留範圍; IPv4 與 IPv6 都判斷。
	*為何公開*: 連線層的驗證與測試都要用它; 它是純函數, 沒有副作用。
	""")]
	public static partial bool IsBlockedAddress(IPAddress Addr);

	[Doc("""
	連線層的位址驗證: 解析、檢查、再用同一個 IP 建立連線。

	*為何不能只在請求前檢查*: 那樣 `HttpClient` 會自己再解析一次 DNS, 兩次之間可被換成內網位址
	(DNS rebinding)。這裡把「檢查的位址」與「連的位址」合成同一個值。
	*重定向*: 每一跳都是一次新的連線, 因此都會走進這裡。
	#Prm[Ctx][連線上下文; 提供目標主機與埠。]
	#Rtn[已連線的網路流。]
	#Throw[BlockedAddressException][位址被擋且未開 `AllowPrivate`。]
	""")]
	private partial ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext Ctx, CT Ct);
}
