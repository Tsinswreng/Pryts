namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
一次成功抓取的結果。

*為何帶最終位址*：重定向之後真正的內容來自另一個位址；模型要引用來源時，
引用的必須是最終位址，否則讀者點過去會多一跳。
""")]
public class WebPage{
	[Doc("最終回應的 HTTP 狀態碼(跟完重定向之後)。")]
	public i32 Status {get;set;}

	[Doc("最終位址; 沒有重定向時等於請求的位址。")]
	public str FinalUrl {get;set;} = "";

	[Doc("回應的媒體型別, 例如 `text/html`; 不含 charset 參數。")]
	public str ContentType {get;set;} = "";

	[Doc("原始正文; HTML 尚未轉成純文本, 由呼叫方決定要原文還是可讀文本。")]
	public str Text {get;set;} = "";

	[Doc("正文是否因大小上限被截斷。")]
	public bool Truncated {get;set;}
}
