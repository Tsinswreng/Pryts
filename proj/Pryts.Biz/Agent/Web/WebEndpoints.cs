namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
Web 層用到的外部端點。

*為何寫成常量*：搜尋供應商只有一個出處，換供應商時改一處即可；
需要按部署切換時由 {{nameof(OptWeb.SearchEndpoint)}} 覆蓋，不必改調用方。
""")]
public static class WebEndpoints{
	[Doc("DuckDuckGo 的 HTML 端點。無金鑰，關鍵詞以 `?q=` 帶上。")]
	public const str DuckDuckGoHtml = "https://html.duckduckgo.com/html/";
}
