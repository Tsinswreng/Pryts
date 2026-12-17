namespace Pryts.Biz.Agent.Tools;

using System.Text;
using System.Text.Json;
using Pryts.Core;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 TodoWriteTool 的函數實現，聲明見 TodoWriteTool.cs。
public partial class TodoWriteTool {
	public partial TodoWriteTool(ISessionStore? Store) {
		this.Store = Store;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。空陣列是合法的「清空」。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetArray("todos", out var Array, out var E1)) {
			return ToolOuts.Err(E1!);
		}

		var Items = new List<TodoItem>();
		var Index = 0;
		foreach (var Elem in Array.EnumerateArray()) {
			if (Elem.ValueKind != JsonValueKind.Object) {
				return ToolOuts.Err($"Argument `todos[{Index}]` must be an object, but got {Elem.ValueKind}.");
			}
			if (!Elem.TryGetProperty("text", out var TextElem)
				|| TextElem.ValueKind != JsonValueKind.String) {
				return ToolOuts.Err($"Argument `todos[{Index}].text` must be a string.");
			}
			var Text = TextElem.GetString()!;
			if (str.IsNullOrWhiteSpace(Text)) {
				return ToolOuts.Err($"Argument `todos[{Index}].text` must not be empty.");
			}

			var Done = false;
			if (Elem.TryGetProperty("done", out var DoneElem)
				&& DoneElem.ValueKind is not JsonValueKind.Null) {
				if (DoneElem.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) {
					return ToolOuts.Err($"Argument `todos[{Index}].done` must be a boolean.");
				}
				Done = DoneElem.GetBoolean();
			} else if (Elem.TryGetProperty("status", out var StatusElem)
				&& StatusElem.ValueKind is not JsonValueKind.Null) {
				if (StatusElem.ValueKind != JsonValueKind.String) {
					return ToolOuts.Err($"Argument `todos[{Index}].status` must be a string.");
				}
				var Status = StatusElem.GetString()!;
				if (string.Equals(Status, "completed", StringComparison.OrdinalIgnoreCase)
					|| string.Equals(Status, "done", StringComparison.OrdinalIgnoreCase)) {
					Done = true;
				} else if (string.Equals(Status, "pending", StringComparison.OrdinalIgnoreCase)
					|| string.Equals(Status, "in_progress", StringComparison.OrdinalIgnoreCase)
					|| string.Equals(Status, "todo", StringComparison.OrdinalIgnoreCase)) {
					Done = false;
				} else {
					return ToolOuts.Err(
						$"Argument `todos[{Index}].status` must be `pending`, `in_progress` or `completed`, but got `{Status}`."
					);
				}
			}

			Items.Add(new TodoItem { Text = Text, Done = Done });
			Index++;
		}

		// 2: 事件寫入通道。優先走引擎門面（審查功-2）: 追加即廣播——Follow 訂閱者
		//    與本輪接收端都收得到, 待辦面板輪內即時更新。
		//    門面缺席（舊測試樁）時降級到注入的存儲: 只落盤不廣播, 行爲與舊版一致。
		var EvWriter = Ctx.EvWriter;
		if (EvWriter is null && Store is null) {
			return ToolOuts.Err("Session store is not available; cannot record the todo list.");
		}

		try {
			// 3: 把完整清單寫成 JSON 陣列。用手寫 writer 是為了 AOT 安全（不經反射序列化）。
			var Json = MkJson(Items);

			// 4: 人類可讀摘要同時放進事件的 Text，日誌與投影不必再解 JSON。
			var Summary = MkSummary(Items);

			// 5: 追加事件。每次呼叫都是新的一條，舊的不刪；投影取最新一條即為當前清單。
			var Ev = SessEvMk.Mk(ESessEvType.Todo);
			Ev.TodoJson = Json;
			Ev.Text = Summary;
			if (EvWriter is not null) {
				await EvWriter.WriteEv(Ev, Ct);
			}
			else {
				await Store!.Append(Ctx.SessId, Ev, Ct);
			}

			return ToolOuts.Ok(Summary);
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return ToolOuts.Err($"Failed to record the todo list: {ex.Message}");
		}
	}

	[Doc("把清單寫成 JSON 陣列；每項固定 `{text, done}`。")]
	static str MkJson(IList<TodoItem> Items) {
		using var Stream = new MemoryStream();
		using (var Writer = new Utf8JsonWriter(Stream)) {
			Writer.WriteStartArray();
			foreach (var Item in Items) {
				Writer.WriteStartObject();
				Writer.WriteString("text", Item.Text);
				Writer.WriteBoolean("done", Item.Done);
				Writer.WriteEndObject();
			}
			Writer.WriteEndArray();
		}
		return Encoding.UTF8.GetString(Stream.ToArray());
	}

	[Doc("人類可讀摘要：一行一項，已完成用 `[x]`，未完成用 `[ ]`。")]
	static str MkSummary(IList<TodoItem> Items) {
		var Sb = new StringBuilder();
		Sb.Append(Todo.I18n("待辦清單")).Append('\n');
		if (Items.Count == 0) {
			Sb.Append(Todo.I18n("（空）")).Append('\n');
			return Sb.ToString();
		}
		var Done = 0;
		foreach (var Item in Items) {
			if (Item.Done) {
				Done++;
			}
			Sb.Append(Item.Done ? "[x] " : "[ ] ").Append(Item.Text).Append('\n');
		}
		Sb.Append('(').Append(Done).Append('/').Append(Items.Count).Append(' ')
			.Append(Todo.I18n("已完成")).Append(')').Append('\n');
		return Sb.ToString();
	}
}
