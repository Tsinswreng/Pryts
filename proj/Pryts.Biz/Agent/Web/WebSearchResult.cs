namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
搜尋結果: 成功帶 {{nameof(Hits)}}(可能為空), 失敗帶 {{nameof(Err)}}。

*空結果不是失敗*：供應商回 200 但沒有結果是正常情形, 由呼叫方回一句
「沒找到」即可, 不該當成錯誤重試。
""")]
public class WebSearchResult{
	[Doc("按相關度排序的結果; 成功但沒結果時為空列表。")]
	public IList<WebSearchHit> Hits {get;set;} = [];

	[Doc("失敗分類; 成功時為 null。")]
	public EWebErr? Err {get;set;}

	[Doc("給模型看的失敗原因; 成功時為 null。一律英文。")]
	public str? ErrMsg {get;set;}

	[Doc("是否成功(空結果也算成功)。")]
	public bool Ok => Err is null;
}
