namespace Pryts.Biz.Agent.Tools;

using System.Text.Json;

// 實現文件：只放 ToolArgs 的函數實現，聲明見 ToolArgs.cs。
public sealed partial class ToolArgs {
	public static partial ToolArgs? TryParse(str ArgsJson, out str? Err) {
		Err = null;

		// 1: 空輸入視同空物件，讓「缺少必填參數」的錯誤能正常報出來。
		var Json = string.IsNullOrWhiteSpace(ArgsJson) ? "{}" : ArgsJson;

		// 2: 解析。容忍結尾逗號與註釋，因為模型偶爾會寫成 JSONC 風格；
		//    其餘語法錯誤照樣轉成工具錯誤。
		JsonDocument Doc;
		try {
			Doc = JsonDocument.Parse(
				Json
				,new JsonDocumentOptions {
					AllowTrailingCommas = true,
					CommentHandling = JsonCommentHandling.Skip,
				}
			);
		} catch (JsonException ex) {
			Err = $"Arguments are not valid JSON: {ex.Message}";
			return null;
		}

		// 3: 根必須是物件；陣列或純量無法按名取參數。
		if (Doc.RootElement.ValueKind != JsonValueKind.Object) {
			var Kind = Doc.RootElement.ValueKind.ToString();
			Doc.Dispose();
			Err = $"Arguments must be a JSON object, but got {Kind}.";
			return null;
		}

		return new ToolArgs {
			_Doc = Doc,
			_Root = Doc.RootElement,
		};
	}

	public partial bool TryGetStr(str Name, out str Value, out str? Err) {
		Value = "";
		if (!TryGetPresent(Name, out var E, out Err)) {
			return false;
		}
		if (E.ValueKind != JsonValueKind.String) {
			Err = ArgTypeErr(Name, "a string", E);
			return false;
		}
		Value = E.GetString()!;
		return true;
	}

	public partial bool TryGetOptStr(str Name, out str? Value, out str? Err) {
		Value = null;
		Err = null;
		if (!_Root.TryGetProperty(Name, out var E) || E.ValueKind == JsonValueKind.Null) {
			return true;
		}
		if (E.ValueKind != JsonValueKind.String) {
			Err = ArgTypeErr(Name, "a string", E);
			return false;
		}
		Value = E.GetString()!;
		return true;
	}

	public partial bool TryGetI64(str Name, i64 Dflt, out i64 Value, out str? Err) {
		// 有默認值的整數是「可選」語義：缺省不是錯誤，直接用默認值。
		Value = Dflt;
		Err = null;
		if (!_Root.TryGetProperty(Name, out var E) || E.ValueKind == JsonValueKind.Null) {
			return true;
		}
		if (E.ValueKind != JsonValueKind.Number || !E.TryGetInt64(out Value)) {
			Err = ArgTypeErr(Name, "an integer", E);
			return false;
		}
		return true;
	}

	public partial bool TryGetOptI64(str Name, out i64? Value, out str? Err) {
		Value = null;
		Err = null;
		if (!_Root.TryGetProperty(Name, out var E) || E.ValueKind == JsonValueKind.Null) {
			return true;
		}
		if (E.ValueKind != JsonValueKind.Number || !E.TryGetInt64(out var V)) {
			Err = ArgTypeErr(Name, "an integer", E);
			return false;
		}
		Value = V;
		return true;
	}

	public partial bool TryGetBool(str Name, bool Dflt, out bool Value, out str? Err) {
		// 有默認值的布林是「可選」語義：缺省不是錯誤，直接用默認值。
		Value = Dflt;
		Err = null;
		if (!_Root.TryGetProperty(Name, out var E) || E.ValueKind == JsonValueKind.Null) {
			return true;
		}
		if (E.ValueKind == JsonValueKind.True) {
			Value = true;
			return true;
		}
		if (E.ValueKind == JsonValueKind.False) {
			Value = false;
			return true;
		}
		Err = ArgTypeErr(Name, "a boolean", E);
		return false;
	}

	public partial bool TryGetArray(str Name, out JsonElement Value, out str? Err) {
		Value = default;
		if (!TryGetPresent(Name, out var E, out Err)) {
			return false;
		}
		if (E.ValueKind != JsonValueKind.Array) {
			Err = ArgTypeErr(Name, "an array", E);
			return false;
		}
		Value = E;
		return true;
	}

	public partial bool TryGetOptArray(str Name, out JsonElement? Value, out str? Err) {
		Value = null;
		Err = null;
		if (!_Root.TryGetProperty(Name, out var E) || E.ValueKind == JsonValueKind.Null) {
			return true;
		}
		if (E.ValueKind != JsonValueKind.Array) {
			Err = ArgTypeErr(Name, "an array", E);
			return false;
		}
		Value = E;
		return true;
	}

	public partial bool TryGetOptStrList(str Name, out IList<str> Value, out str? Err) {
		Value = [];
		Err = null;
		if (!_Root.TryGetProperty(Name, out var E) || E.ValueKind == JsonValueKind.Null) {
			return true;
		}
		if (E.ValueKind != JsonValueKind.Array) {
			Err = ArgTypeErr(Name, "an array of strings", E);
			return false;
		}
		var R = new List<str>();
		var Index = 0;
		foreach (var Item in E.EnumerateArray()) {
			if (Item.ValueKind != JsonValueKind.String) {
				Err = $"Argument `{Name}[{Index}]` must be a string, but got {Item.ValueKind}.";
				return false;
			}
			R.Add(Item.GetString()!);
			Index++;
		}
		Value = R;
		return true;
	}

	public partial void Dispose() {
		_Doc?.Dispose();
		_Doc = null;
	}

	[Doc("取必填參數的元素；缺省或 null 時寫好「缺少參數」的錯誤。")]
	bool TryGetPresent(str Name, out JsonElement E, out str? Err) {
		Err = null;
		if (!_Root.TryGetProperty(Name, out E) || E.ValueKind == JsonValueKind.Null) {
			Err = $"Missing required argument `{Name}`.";
			return false;
		}
		return true;
	}

	[Doc("組型別錯誤的訊息；帶上實際的 JSON 型別，方便模型自己改對。")]
	static str ArgTypeErr(str Name, str Expected, JsonElement E) {
		return $"Argument `{Name}` must be {Expected}, but got {E.ValueKind}.";
	}
}
