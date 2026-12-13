namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
搜尋結果中的一條。

*摘要可能被截斷*：供應商常在摘要末尾加省略號；本層原樣保留，
由模型自己判斷內容是否足夠。
""")]
public class WebSearchHit{
	[Doc("結果標題; 已去標籤與解實體。")]
	public str Title {get;set;} = "";

	[Doc("結果網址; 已還原重定向並轉成絕對位址。")]
	public str Url {get;set;} = "";

	[Doc("結果摘要; 已去標籤與解實體。")]
	public str Snippet {get;set;} = "";
}
