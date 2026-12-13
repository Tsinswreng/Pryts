namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
解析 DuckDuckGo 的 HTML 結果頁。

*為何解析 HTML 而不是官方 API*: 這條路不需要金鑰, 也不必申請配額;
代價是版面對齊要靠測試固定住, 故把選擇器字樣收在本檔。

*維護約定*: DuckDuckGo 的結果頁面版一改, 只需改本檔(以及本檔的測試),
調用方與工具層都不必動。

*網址的兩種形態*: 結果連結可能是 `//duckduckgo.com/l/?uddg=<編碼後的網址>` 這種跳轉鏈,
也可能是相對路徑; 兩者都要還原成最終的絕對網址, 模型才引用得起來。
""")]
public static partial class DuckDuckGoHtml{
	[Doc("結果標題錨點的 CSS 類名片段。")]
	public const str TitleClass = "result__a";

	[Doc("結果摘要的 CSS 類名片段。")]
	public const str SnippetClass = "result__snippet";

	[Doc("""
	結果錨點與其內容。

	*只認 `<a>`*: DuckDuckGo 的結果標題與摘要都是錨點; 若用「任意標籤配對」,
	外層的 `<div class=\"result\">` 會先吃掉整塊, 內層錨點就再也匹配不到。
	""")]
	private static readonly System.Text.RegularExpressions.Regex AnchorRx = new(
		"""<a\b(?<attrs>[^>]*)>(?<inner>.*?)</a\s*>"""
		,System.Text.RegularExpressions.RegexOptions.Singleline
			| System.Text.RegularExpressions.RegexOptions.IgnoreCase
			| System.Text.RegularExpressions.RegexOptions.CultureInvariant
	);

	[Doc($$"""
	解析結果頁。
	#Prm[{{nameof(Html)}}][結果頁的原始 HTML。]
	#Prm[{{nameof(BaseUrl)}}][結果頁的位址; 相對連結以它為基準還原。]
	#Rtn[按出現順序的結果; 沒有結果時為空列表。]
	""")]
	public static partial IList<WebSearchHit> ParseResults(str Html, str BaseUrl);

	[Doc($$"""
	把錨點的 href 還原成絕對網址。
	#Prm[{{nameof(Href)}}][原始 href, 可能含 HTML 實體。]
	#Prm[{{nameof(BaseUrl)}}][結果頁的絕對位址。]
	#Rtn[絕對網址; 還原不了時原樣返回, 交給上層判斷。]
	""")]
	public static partial str NormalizeUrl(str Href, str BaseUrl);

	[Doc("從 `/l/?uddg=...` 這種跳轉鏈取出真正的網址; 不是跳轉鏈時回 false。")]
	private static partial bool TryUnwrapRedirect(str Url, out str Result);
}
