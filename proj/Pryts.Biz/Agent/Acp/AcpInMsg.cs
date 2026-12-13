namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
從客戶端收到的一條訊息, 解析後的分類。

*為何要分類而不是只有「請求」*: 一行 JSON 可能是不該被回應的通知,
也可能是對本端請求的回應(本端目前不發請求, 但協議允許), 還可能是壞掉的輸入。
把分類顯式化, 才不會出現「把通知當請求回了一句」這種協議違規。
""")]
public enum EAcpInKind {
	[Doc("帶 id 與 method 的請求, 必須回一句回應。")]
	Request,
	[Doc("只有 method 的通知, 不可回應。")]
	Notification,
	[Doc("對本端某個請求的回應; 本端目前不發請求, 故收到時只記錄。")]
	Response,
	[Doc("不合法: 壞 JSON, 或缺 jsonrpc／id／method 的組合。")]
	Invalid,
}

[Doc("""
解析後的一條入站訊息。

*欄位有效性*: 依 {{nameof(Kind)}} 而定, 見各欄位註釋。
`Id` 與 `Params` 是 `JsonDocument` 的克隆, 文件釋放後仍可用——這是「id 原樣抄回」的基礎。
""")]
public class AcpInMsg {
	[Doc("訊息分類。")]
	public EAcpInKind Kind { get; set; }

	[Doc("是否有 id 欄位; 通知沒有。")]
	public bool HasId { get; set; }
	[Doc("請求 id 的原樣克隆; 回應時用 `WriteTo` 抄回, 數字精度不會被本端改寫。")]
	public JsonElement Id { get; set; }
	[Doc("方法名; 回應沒有。")]
	public str? Method { get; set; }
	[Doc("方法參數的原樣克隆; 缺省為 null。")]
	public JsonElement? Params { get; set; }

	[Doc("不合法時的錯誤碼; 其他分類為 0。")]
	public i32 ErrCode { get; set; }
	[Doc("不合法時給客戶端的原因, 英文一句話。")]
	public str? ErrMsg { get; set; }

	[Doc("""
	造一條「不合法」的結果。

	#Prm[Code][錯誤碼]
	#Prm[Msg][原因]
	#Rtn[分類為 {{nameof(EAcpInKind.Invalid)}} 的訊息]
	""")]
	public static AcpInMsg Invalid(i32 Code, str Msg) {
		return new AcpInMsg { Kind = EAcpInKind.Invalid, ErrCode = Code, ErrMsg = Msg };
	}
}
