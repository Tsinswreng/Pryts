namespace Pryts.Test.Agent.Tools;

using System.Text.Json;
using System.Text.Json.Nodes;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsTreeTest;

// 實現文件：只放待辦清單用例的實現，聲明見 TestTodoWrite.cs。
public partial class TestTools {
	public partial void RegisterTodoWrite() {
		this.AddTestCase(nameof(TodoWrite_WritesTodoEvent), TodoWrite_WritesTodoEvent!);
		this.AddTestCase(nameof(TodoWrite_EmptyClears), TodoWrite_EmptyClears!);
		this.AddTestCase(nameof(TodoWrite_ReadOnly_Allowed), TodoWrite_ReadOnly_Allowed!);
		this.AddTestCase(nameof(TodoWrite_StoreMissing_Error), TodoWrite_StoreMissing_Error!);
		this.AddTestCase(nameof(TodoWrite_BadStatus_Error), TodoWrite_BadStatus_Error!);
	}

	public partial async Task<nil> TodoWrite_WritesTodoEvent(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Args = new JsonObject {
			["todos"] = new JsonArray(
				new JsonObject { ["text"] = "a", ["done"] = false },
				new JsonObject { ["text"] = "b", ["status"] = "completed" }
			),
		}.ToJsonString();

		var Out = await ToolTestKit.Run(
			new TodoWriteTool(Store)
			,Args
			,"/tmp"
			,SessId: "sess-todo"
		);

		T(!Out.IsError, $"寫待辦不該失敗：{Out.Content}");
		T(Out.Content.Contains("[ ] a"), $"應含未完成項，實際：{Out.Content}");
		T(Out.Content.Contains("[x] b"), $"應含已完成項，實際：{Out.Content}");
		T(Store.Evs.TryGetValue("sess-todo", out var Evs) && Evs.Count == 1, "應寫入一條事件");

		var Ev = Evs![0];
		T(Ev.Type == ESessEvType.Todo, $"事件型別應為 Todo，實際 {Ev.Type}");
		T(!str.IsNullOrWhiteSpace(Ev.TodoJson), "TodoJson 不該為空");
		using var Doc = JsonDocument.Parse(Ev.TodoJson!);
		T(Doc.RootElement.GetArrayLength() == 2, "TodoJson 應有 2 項");
		T(Doc.RootElement[0].GetProperty("done").GetBoolean() == false, "第一項應未完成");
		T(Doc.RootElement[1].GetProperty("done").GetBoolean() == true, "第二項應已完成");
		return NIL;
	}

	public partial async Task<nil> TodoWrite_EmptyClears(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Args = new JsonObject { ["todos"] = new JsonArray() }.ToJsonString();

		var Out = await ToolTestKit.Run(
			new TodoWriteTool(Store)
			,Args
			,"/tmp"
			,SessId: "sess-empty"
		);

		T(!Out.IsError, $"清空不該失敗：{Out.Content}");
		T(Store.Evs["sess-empty"][0].TodoJson == "[]", "TodoJson 應為空陣列");
		return NIL;
	}

	public partial async Task<nil> TodoWrite_ReadOnly_Allowed(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Args = new JsonObject {
			["todos"] = new JsonArray(new JsonObject { ["text"] = "a" }),
		}.ToJsonString();

		var Out = await ToolTestKit.Run(
			new TodoWriteTool(Store)
			,Args
			,"/tmp"
			,EPermMode.ReadOnly
			,"sess-ro"
		);

		T(!Out.IsError, $"只讀模式應放行待辦：{Out.Content}");
		T(Store.Evs.ContainsKey("sess-ro"), "應仍寫入事件");
		return NIL;
	}

	public partial async Task<nil> TodoWrite_StoreMissing_Error(obj? O) {
		var T = Assert.IsTrue;
		var Args = new JsonObject { ["todos"] = new JsonArray() }.ToJsonString();

		var Out = await ToolTestKit.Run(new TodoWriteTool(null), Args, "/tmp");

		T(Out.IsError, "沒有存儲應為錯誤");
		T(Out.Content.Contains("not available"), $"應說明服務不可用，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> TodoWrite_BadStatus_Error(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Args = new JsonObject {
			["todos"] = new JsonArray(
				new JsonObject { ["text"] = "a", ["status"] = "weird" }
			),
		}.ToJsonString();

		var Out = await ToolTestKit.Run(new TodoWriteTool(Store), Args, "/tmp");

		T(Out.IsError, "未知狀態應為錯誤");
		T(Out.Content.Contains("weird"), $"應帶出非法值，實際：{Out.Content}");
		return NIL;
	}
}
