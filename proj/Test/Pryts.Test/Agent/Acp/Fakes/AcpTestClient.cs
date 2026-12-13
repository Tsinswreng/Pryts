namespace Pryts.Test.Agent.Acp.Fakes;

using System.Text;
using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsCore;

[Doc("""
端到端測試用的 ACP 客戶端: 對接一個 {{nameof(ChannelStream)}} 進、一個出。

*它模擬的是真實客戶端的最小行為*: 送一行 JSON、讀一行 JSON、
遇到通知先跳過直到看到自己要的那個回應。
*為何不直接用字串比對*: 回應的欄位順序不是協議的一部分,
先解析再取值才不會因為欄位順序改變就失敗。
""")]
public partial class AcpTestClient {
	[Doc("客戶端 → 伺服器的方向。")]
	public ChannelStream In { get; } = new();

	[Doc("伺服器 → 客戶端的方向。")]
	public ChannelStream Out { get; } = new();

	[Doc("讀取時用的位元組緩衝。")]
	readonly u8[] _ReadBuf = new u8[4096];

	[Doc("建一個客戶端; 兩個方向的流都現成可用。")]
	public partial AcpTestClient();

	[Doc("""
	送一行。

	#Prm[Json][完整的一條 JSON-RPC 訊息, 不含換行]
	#Prm[Ct][取消令牌]
	""")]
	public partial Task Send(str Json, CT Ct);

	[Doc("""
	讀一行(不含換行), 跳過空行。

	#Prm[Ct][取消令牌]
	#Rtn[一行 JSON 文字; 流結尾回 null]
	""")]
	public partial Task<str?> ReadLine(CT Ct);

	[Doc("""
	讀到指定 id 的回應為止, 沿途的非回應訊息收進 {{nameof(Seen)}}。

	#Prm[Id][請求 id 的原文, 例如 `3` 或 `\"a\"`]
	#Prm[Seen][沿途收到的通知等訊息; 依到達順序]
	#Prm[Ct][取消令牌]
	#Rtn[回應那一行]
	""")]
	public partial Task<str> ReadUntilId(str Id, IList<str> Seen, CT Ct);

	[Doc("""
	關閉輸入端, 觸發伺服器的 EOF 收尾。
	""")]
	public partial void CloseInput();

	[Doc("""
	成形一條請求。

	#Prm[Id][數字 id]
	#Prm[Method][方法名]
	#Prm[ParamsJson][參數物件 JSON]
	#Rtn[一行 JSON 文字]
	""")]
	public static partial str MkRequest(i64 Id, str Method, str ParamsJson);

	[Doc("""
	成形一條通知。

	#Prm[Method][方法名]
	#Prm[ParamsJson][參數物件 JSON]
	#Rtn[一行 JSON 文字]
	""")]
	public static partial str MkNotification(str Method, str ParamsJson);

	[Doc("""
	成形 `{\"sessionId\": …}`。

	#Prm[SessId][會話 id]
	#Rtn[參數物件 JSON]
	""")]
	public static partial str MkSessParams(str SessId);
}
