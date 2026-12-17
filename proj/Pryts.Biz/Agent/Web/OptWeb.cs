namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
Web 層的可調參數。

*與工具聲明分開*：這些是部署與測試的旋鈕, 不是模型看得到的參數;
工具聲明裡的參數只有 `url`／`query` 這類使用者輸入。
""")]
public class OptWeb{
	[Doc("整個請求(含讀完正文)的逾時; 逾時後以 Timeout 分類失敗。")]
	public TimeSpan Timeout {get;set;} = TimeSpan.FromSeconds(30);

	[Doc("響應體位元組上限; 超過即以 TooLarge 失敗。預設 2 MiB。")]
	public i32 MaxBytes {get;set;} = 2 * 1024 * 1024;

	[Doc("回給模型的純文本字符上限; 超過就截斷並附註記。")]
	public i32 MaxTextChars {get;set;} = 200_000;

	[Doc("請求帶的 User-Agent。部分站點會拒絕空 UA, 故必須帶。")]
	public str UserAgent {get;set;} = "Pryts/1.0";

	[Doc("最多跟隨幾次重定向。")]
	public i32 MaxRedirects {get;set;} = 10;

	[Doc("搜尋端點; 預設 DuckDuckGo 的 HTML 端點。換供應商只改這裡。")]
	public str SearchEndpoint {get;set;} = WebEndpoints.DuckDuckGoHtml;

	[Doc("搜尋結果預設條數; 工具沒指定時用它。")]
	public i32 SearchLimit {get;set;} = 10;

	[Doc("搜尋結果條數硬上限; 模型要求的條數會被夾到這個範圍。")]
	public i32 SearchLimitMax {get;set;} = 20;

	[Doc("""
	是否允許抓取私網、迴環、連結本地與保留位址。

	*默認關閉的理由*: 模型可以把任意字串當 URL 交給 `web_fetch`;
	若不擋，它就是一個能探測內網與本機埠的 SSRF 通道。

	*為何是全局開關而不是會話級*: 寫配置的人就是機主(桌面單機形態,
	配置檔在本機使用者自己的手裏)——「機主允許自己的模型訪問自己的內網」
	不存在越權的受害者。開關的粒度與配置的粒度對齊, 是刻意爲之。

	*多用戶化時怎麼改*: 一旦出現「配置的人」與「用模型的人」分離
	(多賬號、遠端服務形態), 這裏必須下沉為會話級或使用者級——
	在 {{nameof(SvcWebFetch)}} 的調用端({{nameof(ToolWebFetch)}} 的 Ctx)
	把 AllowPrivate 旗標從會話配置取, 而不是讓所有會話共享這一份。
	抓取器內部的雙保險(逐跳 DNS 檢查＋連線層釘 IP)不用動, 它們本來就逐次生效。
	""")]
	public bool AllowPrivate {get;set;}
}
