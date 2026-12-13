namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
抓取結果: 成功帶 {{nameof(Page)}}, 失敗帶 {{nameof(Err)}} 與 {{nameof(ErrMsg)}}, 兩者互斥。

*為何不用例外*：可預期的網路失敗要回填給模型, 不是程式缺陷;
用結果物件就不必在每個調用點包 try/catch。
""")]
public class WebFetchResult{
	[Doc("成功時的頁面; 失敗時為 null。")]
	public WebPage? Page {get;set;}

	[Doc("失敗分類; 成功時為 null。")]
	public EWebErr? Err {get;set;}

	[Doc("給模型看的失敗原因; 成功時為 null。一律英文。")]
	public str? ErrMsg {get;set;}

	[Doc("是否成功。")]
	public bool Ok => Page is not null;
}
