namespace Pryts.Test.Agent.Web;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `HtmlText`: 標籤切分、分段、連結展開與實體解碼。

*為何單獨測*: 這是純函數, 邊界(引號裡的 `>`、未知實體、空錨點)用字串就能固定住;
一旦它錯了, 抓回來的頁面全是垃圾, 但錯誤不會以例外的形式出現。
""")]
public partial class TestWebTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterHtmlText();

	[Doc("script／style 整段丟棄, 區塊分段, 連結展開成 `文字 (URL)`。")]
	public partial Task<nil> HtmlText_RemovesScriptStyle_ExpandsLinks(obj? O);

	[Doc("行內 HTML 去標籤並摺疊空白。")]
	public partial Task<nil> HtmlText_StripTags_CollapsesWhitespace(obj? O);

	[Doc("命名與數值實體都要解; 未知實體原樣保留。")]
	public partial Task<nil> HtmlText_DecodeEntities_NamedAndNumeric(obj? O);

	[Doc("錨點文字就是網址時不重複輸出。")]
	public partial Task<nil> HtmlText_AnchorTextEqualsHref_NoDuplicate(obj? O);
}
