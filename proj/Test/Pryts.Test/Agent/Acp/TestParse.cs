namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
本分片只測 `{{nameof(AcpCodec.Parse)}}` 這一個函數。

*覆蓋面*: 三種合法形狀(請求／通知／回應)與五種不合法輸入;
每一種都對應協議裡一個明確的要求, 不是為了湊覆蓋率。
""")]
public partial class TestAcpCodec {
	[Doc("掛上 `{{nameof(AcpCodec.Parse)}}` 的用例。")]
	public partial void RegisterParse();

	[Doc("數字 id 的請求解析出 id、方法與參數。")]
	public partial Task<obj?> Parse_RequestWithNumberId(obj? O);

	[Doc("沒有 id 的請求解析成通知。")]
	public partial Task<obj?> Parse_Notification(obj? O);

	[Doc("帶 result 的回應解析成回應。")]
	public partial Task<obj?> Parse_Response(obj? O);

	[Doc("壞 JSON 回 -32700。")]
	public partial Task<obj?> Parse_InvalidJson(obj? O);

	[Doc("jsonrpc 不是 2.0 回 -32600。")]
	public partial Task<obj?> Parse_WrongJsonrpc(obj? O);

	[Doc("id 是物件時回 -32600(協議只允許字串、數字、null)。")]
	public partial Task<obj?> Parse_BadIdType(obj? O);

	[Doc("params 是陣列時回 -32600(ACP 的方法參數一律是物件)。")]
	public partial Task<obj?> Parse_ParamsNotObject(obj? O);

	[Doc("method 不是字串時回 -32600。")]
	public partial Task<obj?> Parse_MethodNotString(obj? O);

	[Doc("既沒有 method 也沒有 result/error 的訊息回 -32600。")]
	public partial Task<obj?> Parse_NeitherMethodNorResponse(obj? O);
}
