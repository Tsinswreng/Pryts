namespace Pryts.Ui.Views.Chat;

using System.Text.Json;
using Pryts.Core;
using Tsinswreng.CsCore;

// 實現文件：只放 TodoJsonReader.Parse 的實現，聲明見 TodoJsonReader.cs。

public static partial class TodoJsonReader {

	public static partial IList<TodoEntry> Parse(str? Json) {
		var R = new List<TodoEntry>();
		if (str.IsNullOrWhiteSpace(Json)) {
			return R;
		}

		try {
			using var Doc = JsonDocument.Parse(Json);
			if (Doc.RootElement.ValueKind != JsonValueKind.Array) {
				AppLog.Warn("待辦事件不是 JSON 陣列，已忽略。");
				return R;
			}

			foreach (var Elem in Doc.RootElement.EnumerateArray()) {
				if (Elem.ValueKind != JsonValueKind.Object) {
					continue;
				}
				// 1: 文字是必要欄位；沒有文字的項沒有顯示價值，跳過而不是給空字串。
				if (!Elem.TryGetProperty("text", out var TextElem)
					|| TextElem.ValueKind != JsonValueKind.String) {
					continue;
				}
				var Text = TextElem.GetString() ?? "";
				if (str.IsNullOrWhiteSpace(Text)) {
					continue;
				}

				// 2: done 缺失時視為未完成：工具允許只寫 text。
				var Done = Elem.TryGetProperty("done", out var DoneElem)
					&& DoneElem.ValueKind == JsonValueKind.True;
				R.Add(new TodoEntry { Text = Text, Done = Done });
			}
		}
		catch (JsonException Ex) {
			AppLog.Warn($"待辦 JSON 解析失敗，已忽略：{Ex.Message}");
			return [];
		}
		return R;
	}
}
