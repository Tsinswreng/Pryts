namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
JSON-RPC 2.0 訊息的解析與成形。

*為何自己寫*: 協議只有三種形狀(請求／通知／回應), 欄位也少;
用 `JsonDocument` 手工判讀, 不但 AOT 安全, 還能把「id 原樣抄回」與
「錯誤回應的 id 用 null」這些細節寫對。

*範圍*: 只認協議要求的部分。`jsonrpc` 必須是 "2.0"; `id` 只接受字串、數字、null;
`params` 只接受物件(ACP 全部方法都用物件參數)。其餘一律 -32600。
""")]
public static partial class AcpCodec {
	[Doc("""
	解析一行文字。

	#Prm[Text][一行 JSON, 不含換行]
	#Rtn[分類結果; 不合法時 `Kind` 為 {{nameof(EAcpInKind.Invalid)}}]
	""")]
	public static partial AcpInMsg Parse(str Text);

	[Doc("""
	成形一條成功回應。

	#Prm[Id][請求 id 的原樣克隆; `Undefined` 時寫 null]
	#Prm[ResultJson][結果物件的 JSON 文字]
	#Rtn[一行 JSON(不含換行)]
	""")]
	public static partial str MkResult(JsonElement Id, str ResultJson);

	[Doc("""
	成形一條錯誤回應。

	#Prm[Id][請求 id 的原樣克隆; `Undefined` 時寫 null]
	#Prm[Code][錯誤碼]
	#Prm[Message][原因]
	#Prm[DataJson][可選的附加資料, 物件 JSON 文字; null 表示不寫]
	#Rtn[一行 JSON(不含換行)]
	""")]
	public static partial str MkErr(JsonElement Id, i32 Code, str Message, str? DataJson = null);

	[Doc("""
	成形一條通知。

	#Prm[Method][方法名]
	#Prm[ParamsJson][參數物件的 JSON 文字]
	#Rtn[一行 JSON(不含換行)]
	""")]
	public static partial str MkNotification(str Method, str ParamsJson);

	[Doc("""
	把 id 原樣寫進寫入器。

	*為何要單獨一個函數*: 請求可能用字串 id 也可能用數字 id, 還可能用 null;
	三種都必須原樣回。`Undefined`(解析失敗、沒有 id)則寫 null, 這是 JSON-RPC 對
	「無法關聯到請求」的規定。

	#Prm[Writer][目標寫入器]
	#Prm[Id][要寫的 id]
	""")]
	public static partial void WriteId(Utf8JsonWriter Writer, JsonElement Id);
}
