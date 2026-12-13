using Pryts.Core.Session;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現文件：只放 TestChatTodo 分片的實現，聲明見 TestChatTodo.cs。

public partial class TestVmChat {
	public partial void RegisterChatTodo() {
		this.AddTestCase(nameof(Chat_Todo_ParsesAndReplaces), Chat_Todo_ParsesAndReplaces!);
		this.AddTestCase(nameof(Chat_Todo_ToggleAndBadJson), Chat_Todo_ToggleAndBadJson!);
	}

	public partial async Task<nil> Chat_Todo_ParsesAndReplaces(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";

		// 1: 第一份待辦：兩項，一項已完成。
		var First = SessEvMk.Mk(ESessEvType.Todo);
		First.TodoJson = """[{"text":"寫測試","done":true},{"text":"跑測試","done":false}]""";
		Fake.FollowScript = [First];
		await Vm.FollowAsync("s1", CT.None);

		T(Vm.HasTodos, "有待辦時 HasTodos 應為真");
		T(Vm.Todos.Count == 2, $"應解析出 2 項，實際 {Vm.Todos.Count}");
		T(Vm.Todos[0].Text == "寫測試", "第一項文字應保留");
		T(Vm.Todos[0].Done, "第一項應標成已完成");
		T(Vm.Todos[0].Mark == "✓", "已完成應顯示勾號");
		T(!Vm.Todos[1].Done, "第二項應未完成");
		T(Vm.Todos[1].Mark == "○", "未完成應顯示空心圓");
		T(Vm.TodoTitle.Contains("1/2", StringComparison.Ordinal), $"標題應帶完成數，實際 '{Vm.TodoTitle}'");

		// 2: 第二份待辦整份覆蓋，而不是追加。
		var Second = SessEvMk.Mk(ESessEvType.Todo);
		Second.TodoJson = """[{"text":"只剩這一項","done":false}]""";
		Fake.FollowScript = [Second];
		await Vm.FollowAsync("s1", CT.None);

		T(Vm.Todos.Count == 1, $"後一條事件應覆蓋前一條，實際 {Vm.Todos.Count} 項");
		T(Vm.Todos[0].Text == "只剩這一項", "應是最新一份的內容");
		return NIL;
	}

	public partial async Task<nil> Chat_Todo_ToggleAndBadJson(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";

		// 1: 預設展開，切換後收起。
		T(Vm.TodoExpanded, "待辦區預設應展開");
		Vm.ToggleTodo();
		T(!Vm.TodoExpanded, "切換後應收起");
		Vm.ToggleTodo();
		T(Vm.TodoExpanded, "再切換應回到展開");

		// 2: 壞 JSON 只讓待辦變空，不拋例外。
		Vm.ApplyTodos("這不是 JSON");
		T(!Vm.HasTodos, "解析失敗應視為沒有待辦");
		T(Vm.Todos.Count == 0, "解析失敗不該留下半份清單");

		// 3: null 與空陣列也安全。
		Vm.ApplyTodos(null);
		T(!Vm.HasTodos, "null 應視為沒有待辦");
		Vm.ApplyTodos("[]");
		T(!Vm.HasTodos, "空陣列應視為沒有待辦");
		return NIL;
	}
}
