namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpParams)}} 的實現。")]
public partial class AcpParams {
	public partial AcpParams(JsonElement? Root) {
		// 1: 只是包一層, 沒有東西要驗; 參數的合法性由各 TryXxx 負責。
		this.Root = Root;
	}

	[Doc("""
	取出指定名稱的欄位。

	#Prm[Name][欄位名]
	#Prm[Val][欄位值; 取不到時為 `Undefined`]
	#Rtn[欄位存在為真; null 也算存在]
	""")]
	bool TryGet(str Name, out JsonElement Val) {
		// 1: 沒有 params 就沒有欄位; 有 params 但不是物件也不可能取到(解析階段已擋)。
		if (Root is not { ValueKind: JsonValueKind.Object } Obj) {
			Val = default;
			return false;
		}
		return Obj.TryGetProperty(Name, out Val);
	}

	public partial bool TryStr(str Name, out str Val) {
		// 1: 不是字串或根本沒有, 都算失敗; 呼叫方會回 -32602。
		if (!TryGet(Name, out var El) || El.ValueKind != JsonValueKind.String) {
			Val = "";
			return false;
		}
		// 2: JSON 的 null 不會走到這裡(它有自己的 ValueKind), 故 GetString 不會回 null。
		Val = El.GetString() ?? "";
		return true;
	}

	public partial bool TryI64(str Name, out i64 Val) {
		// 1: 先取字串; 游標在協議上是字串。
		if (!TryStr(Name, out var Text)) {
			Val = 0;
			return false;
		}
		// 2: 不是合法整數就當參數錯, 不擅自當 0。
		if (!i64.TryParse(Text, System.Globalization.NumberStyles.Integer
			, System.Globalization.CultureInfo.InvariantCulture, out Val)) {
			Val = 0;
			return false;
		}
		return true;
	}

	public partial bool TryArr(str Name, out JsonElement Val) {
		// 1: 只認陣列; 空陣列是合法的值, 由呼叫方決定語義。
		if (!TryGet(Name, out Val) || Val.ValueKind != JsonValueKind.Array) {
			Val = default;
			return false;
		}
		return true;
	}

	public partial bool TryObj(str Name, out JsonElement Val) {
		// 1: 只認物件; ACP 的方法參數全部是物件。
		if (!TryGet(Name, out Val) || Val.ValueKind != JsonValueKind.Object) {
			Val = default;
			return false;
		}
		return true;
	}

	public partial bool Has(str Name) {
		// 1: 存在且不是 JSON null 才算有值; 客戶端把可選欄位設成 null 與省略等價。
		return TryGet(Name, out var El) && El.ValueKind != JsonValueKind.Null;
	}
}
