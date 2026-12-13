namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpCodec)}} 的 `Parse` 分片實現。")]
public partial class TestAcpCodec {
	public partial void RegisterParse() {
		this.AddTestCase(nameof(Parse_RequestWithNumberId), Parse_RequestWithNumberId!);
		this.AddTestCase(nameof(Parse_Notification), Parse_Notification!);
		this.AddTestCase(nameof(Parse_Response), Parse_Response!);
		this.AddTestCase(nameof(Parse_InvalidJson), Parse_InvalidJson!);
		this.AddTestCase(nameof(Parse_WrongJsonrpc), Parse_WrongJsonrpc!);
		this.AddTestCase(nameof(Parse_BadIdType), Parse_BadIdType!);
		this.AddTestCase(nameof(Parse_ParamsNotObject), Parse_ParamsNotObject!);
		this.AddTestCase(nameof(Parse_MethodNotString), Parse_MethodNotString!);
		this.AddTestCase(nameof(Parse_NeitherMethodNorResponse), Parse_NeitherMethodNorResponse!);
	}

	public partial Task<obj?> Parse_RequestWithNumberId(obj? O) {
		var T = Assert.IsTrue;
		// 1: 一條最普通的請求: 數字 id、方法、物件參數。
		var Msg = AcpCodec.Parse("""
			{"jsonrpc":"2.0","id":7,"method":"session/new","params":{"cwd":"/tmp"}}
			""");
		// 2: 分類、id 原文、方法都要對; 參數要能真的取出來(克隆後仍有效)。
		T(Msg.Kind == EAcpInKind.Request, "a message with an id and a method is a request");
		T(Msg.HasId, "the request carries an id");
		T(Msg.Id.GetRawText() == "7", $"id must be preserved verbatim, got {Msg.Id.GetRawText()}");
		T(Msg.Method == AcpMethods.SessionNew, "the method is preserved");
		T(Msg.Params!.Value.GetProperty(AcpWire.Cwd).GetString() == "/tmp", "params are readable after the document is disposed");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_Notification(obj? O) {
		var T = Assert.IsTrue;
		// 1: 沒有 id 的一律是通知, 不得當成請求回一句。
		var Msg = AcpCodec.Parse("""
			{"jsonrpc":"2.0","method":"session/cancel","params":{"sessionId":"s1"}}
			""");
		T(Msg.Kind == EAcpInKind.Notification, "a message without an id is a notification");
		T(!Msg.HasId, "the notification has no id");
		T(Msg.Params!.Value.GetProperty(AcpWire.SessionId).GetString() == "s1", "params are readable");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_Response(obj? O) {
		var T = Assert.IsTrue;
		// 1: 對本端請求的回應: id + result, 沒有 method。
		var Msg = AcpCodec.Parse("""
			{"jsonrpc":"2.0","id":"abc","result":{}}
			""");
		T(Msg.Kind == EAcpInKind.Response, "id plus result is a response");
		T(Msg.Id.GetRawText() == "\"abc\"", $"string ids must be preserved, got {Msg.Id.GetRawText()}");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_InvalidJson(obj? O) {
		var T = Assert.IsTrue;
		// 1: 不是 JSON 就只能回解析錯誤, 不能猜客戶端想幹什麼。
		var Msg = AcpCodec.Parse("{not json");
		T(Msg.Kind == EAcpInKind.Invalid, "broken JSON is invalid");
		T(Msg.ErrCode == AcpErrCode.ParseError, $"expected -32700, got {Msg.ErrCode}");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_WrongJsonrpc(obj? O) {
		var T = Assert.IsTrue;
		// 1: 協議版本鍵缺失或不是 2.0 都不合法。
		var Missing = AcpCodec.Parse("""{"id":1,"method":"initialize"}""");
		var Wrong = AcpCodec.Parse("""{"jsonrpc":"1.0","id":1,"method":"initialize"}""");
		T(Missing.Kind == EAcpInKind.Invalid && Missing.ErrCode == AcpErrCode.InvalidRequest, "missing jsonrpc is an invalid request");
		T(Wrong.Kind == EAcpInKind.Invalid && Wrong.ErrCode == AcpErrCode.InvalidRequest, "jsonrpc must be 2.0");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_BadIdType(obj? O) {
		var T = Assert.IsTrue;
		// 1: 物件型別的 id 無法原樣抄回, 必須拒絕。
		var Msg = AcpCodec.Parse("""{"jsonrpc":"2.0","id":{"a":1},"method":"x"}""");
		T(Msg.Kind == EAcpInKind.Invalid && Msg.ErrCode == AcpErrCode.InvalidRequest, "object ids are rejected");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_ParamsNotObject(obj? O) {
		var T = Assert.IsTrue;
		// 1: ACP 全部方法都用物件參數; 陣列參數一定是客戶端搞錯了。
		var Msg = AcpCodec.Parse("""{"jsonrpc":"2.0","id":1,"method":"x","params":[1,2]}""");
		T(Msg.Kind == EAcpInKind.Invalid && Msg.ErrCode == AcpErrCode.InvalidRequest, "array params are rejected");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_MethodNotString(obj? O) {
		var T = Assert.IsTrue;
		// 1: 方法名是字串; 其他型別無法路由。
		var Msg = AcpCodec.Parse("""{"jsonrpc":"2.0","id":1,"method":42}""");
		T(Msg.Kind == EAcpInKind.Invalid && Msg.ErrCode == AcpErrCode.InvalidRequest, "non-string methods are rejected");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_NeitherMethodNorResponse(obj? O) {
		var T = Assert.IsTrue;
		// 1: 只有 id 什麼都不是; 協議沒有這種形狀。
		var Msg = AcpCodec.Parse("""{"jsonrpc":"2.0","id":1}""");
		T(Msg.Kind == EAcpInKind.Invalid && Msg.ErrCode == AcpErrCode.InvalidRequest, "bare id is invalid");
		return Task.FromResult<obj?>(NIL);
	}
}
