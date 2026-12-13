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
}
