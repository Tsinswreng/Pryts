namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("""
本分片只測回應／通知的成形(`{{nameof(AcpCodec.MkResult)}}`、
`{{nameof(AcpCodec.MkErr)}}`、`{{nameof(AcpCodec.MkNotification)}}`)。

*重點*: id 必須原樣抄回(數字精度不能被本端改寫), 錯誤一定要有 code 與 message。
""")]
public partial class TestAcpCodec {
	[Doc("掛上成形函數的用例。")]
	public partial void RegisterMkMessage();

	[Doc("成功回應把 id 與 result 原樣寫出。")]
	public partial Task<obj?> MkResult_EchoIdAndResult(obj? O);

	[Doc("字串 id 原樣保留(含跳脫字元)。")]
	public partial Task<obj?> MkResult_StringId(obj? O);

	[Doc("沒有 id 的錯誤回應寫 null, 這是 JSON-RPC 對「無法關聯」的規定。")]
	public partial Task<obj?> MkErr_UndefinedIdWritesNull(obj? O);

	[Doc("通知沒有 id 欄位, 且方法與參數都在。")]
	public partial Task<obj?> MkNotification_Shape(obj? O);

	[Doc("超大整數 id 原樣保留, 不被轉成浮點數。")]
	public partial Task<obj?> MkResult_BigIntegerId(obj? O);
}
