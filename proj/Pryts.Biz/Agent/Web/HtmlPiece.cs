namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
HTML 的一個片段: 要麼是一個標籤, 要麼是一段文字。

*為何先切片段再各自解釋*: 轉純文本與抽取搜尋結果看的是同一份結構,
先做一次詞法切分, 兩邊都不必各自再寫掃描器與引號處理。
""")]
public class HtmlPiece{
	[Doc("是否為標籤; 為假時 {{nameof(Inner)}} 是文字節點。")]
	public bool IsTag {get;set;}

	[Doc("是否為結束標籤(`</x>`); 文字節點恆為假。")]
	public bool IsEndTag {get;set;}

	[Doc("是否為自閉合標籤(`<x/>` 或 `<br>` 這類空元素)。")]
	public bool SelfClosing {get;set;}

	[Doc("標籤名(小寫); 文字節點為空串。")]
	public str Name {get;set;} = "";

	[Doc("標籤: 名稱之後的屬性原文; 文字節點: 文字內容。")]
	public str Inner {get;set;} = "";
}
