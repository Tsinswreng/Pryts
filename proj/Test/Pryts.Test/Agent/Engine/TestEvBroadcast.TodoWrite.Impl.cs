namespace Pryts.Test.Agent.Engine;

using System.Text.Json.Nodes;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件: 只放本分片用例的實現, 聲明見 TestEvBroadcast.TodoWrite.cs。
public partial class TestEvBroadcast {

	public partial void RegisterTodoWriteBroadcast() {
		this.AddTestCase(nameof(TodoWrite_EventIsBroadcastDuringTurn), TodoWrite_EventIsBroadcastDuringTurn!);
	}

	public partial async Task<nil> TodoWrite_EventIsBroadcastDuringTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 真的待辦工具, 存儲降級通道照常注入（門面優先生效）。
		Env.Tools.All.Add(new TodoWriteTool(Env.Store));
		// 腳本: 第一步調 todo_write, 第二步收尾。
		var Args = new JsonObject {
			["todos"] = new JsonArray(new JsonObject { ["text"] = "first", ["done"] = false }),
		}.ToJsonString();
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "todo_write", Args),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("done"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);

		// 訂閱者在輪開始前掛上, 等待 Todo 事件經 Hub 到達（功-2 的核心斷言）。
		var SawTodo = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		SessEv? TodoEv = null;
		var FollowTask = Task.Run(async () => {
			await foreach (var Ev in Env.Agent.Follow(Meta.Id, CancellationToken.None)) {
				if (Ev.Type == ESessEvType.Todo) {
					TodoEv = Ev;
					SawTodo.TrySetResult(true);
				}
			}
		});

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "make a todo" }, null, CancellationToken.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應自然結束，實際 {Stop}");

		var Got = await Task.WhenAny(SawTodo.Task, Task.Delay(5000));
		T(ReferenceEquals(Got, SawTodo.Task), "Follow 訂閱者應在輪內收到 Todo 事件");
		T(TodoEv is not null && !str.IsNullOrWhiteSpace(TodoEv.TodoJson), "Todo 事件應帶清單 JSON");

		// 日誌同樣要有（追加與廣播是同一條事件的兩面）。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs.Count(x => x.Type == ESessEvType.Todo) == 1, "日誌應恰有一條 Todo 事件");

		Env.Agent.Cancel(Meta.Id);
		await Task.WhenAny(FollowTask, Task.Delay(2000));
		return NIL;
	}
}
