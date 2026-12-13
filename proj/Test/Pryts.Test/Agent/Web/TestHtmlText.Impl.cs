//Impl: 聲明見 TestHtmlText.cs。
namespace Pryts.Test.Agent.Web;

using Pryts.Biz.Agent.Web;
using Tsinswreng.CsTreeTest;

public partial class TestWebTools{
	public partial void RegisterHtmlText(){
		this.AddTestCase(nameof(HtmlText_RemovesScriptStyle_ExpandsLinks), HtmlText_RemovesScriptStyle_ExpandsLinks!);
		this.AddTestCase(nameof(HtmlText_StripTags_CollapsesWhitespace), HtmlText_StripTags_CollapsesWhitespace!);
		this.AddTestCase(nameof(HtmlText_DecodeEntities_NamedAndNumeric), HtmlText_DecodeEntities_NamedAndNumeric!);
		this.AddTestCase(nameof(HtmlText_AnchorTextEqualsHref_NoDuplicate), HtmlText_AnchorTextEqualsHref_NoDuplicate!);
	}

	public partial async Task<nil> HtmlText_RemovesScriptStyle_ExpandsLinks(obj? O){
		var T = Assert.IsTrue;
		var Html = """
			<html><head><style>.a{color:red}</style></head>
			<body><h1>標題</h1><p>前段</p><p>後段 <a href="https://e.com/x">連結</a></p>
			<script>evil()</script></body></html>
			""";

		var Text = HtmlText.ToText(Html);

		T(Text.Contains("標題"), $"應保留標題：{Text}");
		T(Text.Contains("前段") && Text.Contains("後段"), $"應保留段落：{Text}");
		T(Text.Contains("連結 (https://e.com/x)"), $"連結應展開：{Text}");
		T(!Text.Contains("evil()"), "script 內容必須丟棄");
		T(!Text.Contains("color:red"), "style 內容必須丟棄");
		// 段落之間要有空行, 否則整頁會擠成一行。
		T(Text.Contains("\n\n"), $"區塊之間應空行：{Text}");
		return NIL;
	}

	public partial async Task<nil> HtmlText_StripTags_CollapsesWhitespace(obj? O){
		var T = Assert.IsTrue;
		var Text = HtmlText.StripTags("<b>a</b>\n   <i>b</i>\t&amp; <br> c");

		T(Text == "a b & c", $"去標籤後應單行且解實體，實際 `{Text}`");
		return NIL;
	}

	public partial async Task<nil> HtmlText_DecodeEntities_NamedAndNumeric(obj? O){
		var T = Assert.IsTrue;

		T(HtmlText.DecodeEntities("&lt;&gt;&quot;&apos;&amp;") == "<>\"'&", "命名實體錯");
		T(HtmlText.DecodeEntities("&#65;&#x42;&#x1F600;") == "AB\uD83D\uDE00", "數值實體錯");
		// 認不得的實體原樣保留, 不吞內容。
		T(HtmlText.DecodeEntities("&bogus;x") == "&bogus;x", "未知實體應原樣保留");
		return NIL;
	}

	public partial async Task<nil> HtmlText_AnchorTextEqualsHref_NoDuplicate(obj? O){
		var T = Assert.IsTrue;
		var Text = HtmlText.ToText("""<p><a href="https://e.com">https://e.com</a></p>""");

		T(Text == "https://e.com", $"文字與網址相同時不該重複，實際 `{Text}`");
		return NIL;
	}
}
