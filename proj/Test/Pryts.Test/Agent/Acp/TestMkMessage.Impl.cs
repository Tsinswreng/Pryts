namespace Pryts.Test.Agent.Acp;

using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpCodec)}} 的成形分片實現。")]
public partial class TestAcpCodec {
	public partial void RegisterMkMessage() {
		this.AddTestCase(nameof(MkResult_EchoIdAndResult), MkResult_EchoIdAndResult!);
		this.AddTestCase(nameof(MkResult_StringId), MkResult_StringId!);
		this.AddTestCase(nameof(MkErr_UndefinedIdWritesNull), MkErr_UndefinedIdWritesNull!);
		this.AddTestCase(nameof(MkNotification_Shape), MkNotification_Shape!);
		this.AddTestCase(nameof(MkResult_BigIntegerId), MkResult_BigIntegerId!);
	}

	public partial Task<obj?> MkResult_EchoIdAndResult(obj? O) {
		var T = Assert.IsTrue;
		// 1: 先解析一個請求拿到 id 元素, 再成形回應——這正是伺服器的做法。
		var Req = AcpCodec.Parse("""{"jsonrpc":"2.0","id":3,"method":"session/list"}""");
		var Line = AcpCodec.MkResult(Req.Id, """{"sessions":[]}""");

		// 2: 回應外殼與 id、result 都要在。
		using var Doc = JsonDocument.Parse(Line);
		var Root = Doc.RootElement;
		T(Root.GetProperty(AcpWire.Jsonrpc).GetString() == AcpWire.JsonrpcVersion, "jsonrpc is 2.0");
		T(Root.GetProperty(AcpWire.Id).GetRawText() == "3", "the id is echoed verbatim");
		T(Root.GetProperty(AcpWire.Result).GetProperty(AcpWire.Sessions).GetArrayLength() == 0, "the result object is inlined, not escaped");
		T(!Root.TryGetProperty(AcpWire.Error, out _), "a successful response has no error member");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> MkResult_StringId(obj? O) {
		var T = Assert.IsTrue;
		// 1: 字串 id 要原樣抄回, 連跳脫順序都不能被改寫成別的等價字串。
		var Req = AcpCodec.Parse("""{"jsonrpc":"2.0","id":"a\"b","method":"initialize"}""");
		var Line = AcpCodec.MkResult(Req.Id, "{}");
		using var Doc = JsonDocument.Parse(Line);
		T(Doc.RootElement.GetProperty(AcpWire.Id).GetString() == "a\"b", "string ids survive the round trip");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> MkErr_UndefinedIdWritesNull(obj? O) {
		var T = Assert.IsTrue;
		// 1: 解析失敗時手上沒有 id; 協議要求此時寫 null。
		var Line = AcpCodec.MkErr(default, AcpErrCode.ParseError, "broken");
		using var Doc = JsonDocument.Parse(Line);
		var Root = Doc.RootElement;
		T(Root.GetProperty(AcpWire.Id).ValueKind == JsonValueKind.Null, "an unknown id is written as null");
		T(Root.GetProperty(AcpWire.Error).GetProperty(AcpWire.Code).GetInt32() == AcpErrCode.ParseError, "the error code is preserved");
		T(Root.GetProperty(AcpWire.Error).GetProperty(AcpWire.Message).GetString() == "broken", "the message is preserved");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> MkNotification_Shape(obj? O) {
		var T = Assert.IsTrue;
		// 1: 通知沒有 id; 有 id 就會被客戶端當成要回應的請求。
		var Line = AcpCodec.MkNotification(AcpMethods.SessionUpdateNotification, """{"sessionId":"s1"}""");
		using var Doc = JsonDocument.Parse(Line);
		var Root = Doc.RootElement;
		T(!Root.TryGetProperty(AcpWire.Id, out _), "notifications carry no id");
		T(Root.GetProperty(AcpWire.Method).GetString() == AcpMethods.SessionUpdateNotification, "the method is written");
		T(Root.GetProperty(AcpWire.Params).GetProperty(AcpWire.SessionId).GetString() == "s1", "params are inlined");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> MkResult_BigIntegerId(obj? O) {
		var T = Assert.IsTrue;
		// 1: 超過 double 精度的整數若被轉成浮點就會失真; 原樣抄寫才不會。
		var Req = AcpCodec.Parse("""{"jsonrpc":"2.0","id":9007199254740993,"method":"initialize"}""");
		var Line = AcpCodec.MkResult(Req.Id, "{}");
		using var Doc = JsonDocument.Parse(Line);
		T(
			Doc.RootElement.GetProperty(AcpWire.Id).GetRawText() == "9007199254740993"
			, "large integer ids keep every digit"
		);
		return Task.FromResult<obj?>(NIL);
	}
}
