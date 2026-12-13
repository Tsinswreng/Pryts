namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
方法參數的讀取器: 把 `JsonElement` 的判空、型別檢查收在一處。

*為何要有它*: 每個處理器都要回答「這個欄位在不在、型別對不對」;
若各處自己 `TryGetProperty` + `ValueKind` 判斷, 錯誤訊息就會各說各話,
而且漏一個型別檢查就是一個 500。
*設計*: 一律用 `TryXxx(out ...)`, 失敗時呼叫方回一個明確的 -32602;
不拋例外, 因為參數錯是協議上的正常回應。
""")]
public partial class AcpParams {
	[Doc("參數物件; 沒有參數時為 null。")]
	public JsonElement? Root { get; set; }

	[Doc("""
	包一個參數物件。

	#Prm[Root][參數物件; null 表示這次請求沒有 params]
	""")]
	public partial AcpParams(JsonElement? Root);

	[Doc("""
	取字串欄位。

	#Prm[Name][欄位名]
	#Prm[Val][欄位值; 失敗時為空字串]
	#Rtn[欄位存在且是非 null 字串為真]
	""")]
	public partial bool TryStr(str Name, out str Val);

	[Doc("""
	取整數欄位。

	*用途*: 分頁游標是字串, 但本端內部用整數偏移; 轉換失敗就當參數錯。

	#Prm[Name][欄位名]
	#Prm[Val][欄位值; 失敗時為 0]
	#Rtn[欄位存在且能解析成 64 位整數為真]
	""")]
	public partial bool TryI64(str Name, out i64 Val);

	[Doc("""
	取陣列欄位。

	#Prm[Name][欄位名]
	#Prm[Val][欄位值; 失敗時為 `Undefined`]
	#Rtn[欄位存在且是陣列為真]
	""")]
	public partial bool TryArr(str Name, out JsonElement Val);

	[Doc("""
	取物件欄位。

	#Prm[Name][欄位名]
	#Prm[Val][欄位值; 失敗時為 `Undefined`]
	#Rtn[欄位存在且是物件為真]
	""")]
	public partial bool TryObj(str Name, out JsonElement Val);

	[Doc("""
	欄位是否存在且不是 null。

	#Prm[Name][欄位名]
	#Rtn[存在且非 null 為真]
	""")]
	public partial bool Has(str Name);
}
