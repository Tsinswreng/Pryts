namespace Pryts.Biz.Agent.Web;

using System.Text;
using Tsinswreng.CsCore;

[Doc("""
把 HTML 變成可讀純文本。

*不是瀏覽器*: 只做模型閱讀所需的最小集合——去掉 `script`／`style` 的原始碼,
按區塊元素分段, 行內連結寫成 `文字 (URL)`, 解常用實體。
不處理表格對齊、CSS 佈局這類呈現問題。

*為何自己寫*: 專案是 AOT 且不引第三方套件; 而這裡的需求只有「切標籤、分段、解實體」三件事,
一個引號感知的掃描器就夠, 比帶一整套 HTML 解析器更可控。
""")]
public static partial class HtmlText{
	[Doc($$"""
	把 HTML 轉成可讀純文本。
	#Prm[{{nameof(Html)}}][原始 HTML。]
	#Rtn[分段後的純文本; `script`／`style` 已整段丟棄, 連結已展開成 `文字 (URL)`。]
	""")]
	public static partial str ToText(str Html);

	[Doc($$"""
	去掉所有標籤、只留文字並解實體; 行內 HTML(例如搜尋摘要)用。
	#Prm[{{nameof(Html)}}][可能含標籤的文字。]
	#Rtn[單行化的純文字; 空白已摺疊。]
	""")]
	public static partial str StripTags(str Html);

	[Doc($$"""
	解 HTML 實體; 認不得的實體原樣保留, 不吞掉內容。
	#Prm[{{nameof(Text)}}][含實體的文字。]
	#Rtn[解碼後的文字。]
	""")]
	public static partial str DecodeEntities(str Text);

	[Doc($$"""
	從標籤的屬性原文裡取一個屬性值; 找不到回 null。
	#Prm[{{nameof(Inner)}}][{{nameof(HtmlPiece.Inner)}}, 即標籤名之後的原文。]
	#Prm[{{nameof(Name)}}][屬性名, 比較時不分大小寫。]
	#Rtn[已解實體的屬性值; 無值的屬性回空串; 找不到回 null。]
	""")]
	public static partial str? TryGetAttr(str Inner, str Name);

	[Doc($$"""
	把 HTML 切成標籤與文字片段。
	#Prm[{{nameof(Html)}}][原始 HTML。]
	#Rtn[按出現順序的片段; 註釋與宣告直接丟棄, `script`／`style` 的內容整段丟棄。]
	""")]
	public static partial IEnumerable<HtmlPiece> Split(str Html);

	[Doc("找標籤的結尾 `>`; 認得屬性值裡的引號, 不會被 `>` 誤斷。")]
	private static partial i32 FindTagEnd(str Html, i32 From);

	[Doc("摺疊空白與過多的換行; 這是純文本好不好讀的關鍵。")]
	private static partial str Normalize(str Text);

	[Doc("是否是主要區塊元素; 這些元素前後要空一行。")]
	private static partial bool IsMajorBlock(str Name);

	[Doc("把行內連結展開成 `文字 (URL)`; 文字就是網址時不重複。")]
	private static partial void AppendAnchor(StringBuilder Sb, i32 AnchorStart, str? Href);

	[Doc("斷行; 已經在行尾時不重複加。")]
	private static partial void AppendNewline(StringBuilder Sb, i32 Count);

	[Doc("造一個文字片段。")]
	private static partial HtmlPiece MkText(str Text);

	[Doc("HTML 標籤名的合法字元。")]
	private static partial bool IsNameChar(char C);

	[Doc("判斷 `Html` 在 `At` 處是否以 `Prefix` 開頭, 且不越界。")]
	private static partial bool IsAt(str Html, i32 At, str Prefix);
}
