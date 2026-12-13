namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
JSON-RPC 2.0 與 ACP 的標準錯誤碼。

*為何用常量而不是枚舉*: 錯誤碼要原樣寫進 JSON, 用整數常量最直接;
枚舉還要再轉一次型別, 徒增噪音。
*取值範圍*: -32700～-32600 是 JSON-RPC 規定; -32800 借用 LSP 的「請求已取消」;
-32000～-32099 留給協議層自訂, ACP 用了 -32000(需登入) 與 -32002(資源不存在)。

#See[ACP ErrorCode](https://agentclientprotocol.com/protocol/schema#errorcode)
""")]
public static class AcpErrCode {
	[Doc("收到的不是合法 JSON。")]
	public const i32 ParseError = -32700;
	[Doc("是合法 JSON, 但不是合法的 JSON-RPC 訊息。")]
	public const i32 InvalidRequest = -32600;
	[Doc("方法不存在, 或本端明確不支援。")]
	public const i32 MethodNotFound = -32601;
	[Doc("參數缺失、型別不對、或語義上不合法。")]
	public const i32 InvalidParams = -32602;
	[Doc("本端內部錯誤; 呼叫方原本的請求是合法的。")]
	public const i32 InternalError = -32603;
	[Doc("請求被取消; 用於連線關閉這類外部取消。")]
	public const i32 RequestCancelled = -32800;
	[Doc("操作前需要先登入。本端不需要登入, 保留常量以免與協議對不上。")]
	public const i32 AuthRequired = -32000;
	[Doc("指定的資源(會話、檔案等)不存在。")]
	public const i32 ResourceNotFound = -32002;
}
