namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件: 只放本分片用例的實現, 聲明見 TestMsgQueue.Queue.cs。
public partial class TestMsgQueue {

	public partial void RegisterQueue() {
		this.AddTestCase(nameof(Send_BusyNextStep_InsertedAfterTools), Send_BusyNextStep_InsertedAfterTools!);
		this.AddTestCase(nameof(Send_BusyNextTurn_StartsNewTurn), Send_BusyNextTurn_StartsNewTurn!);
		this.AddTestCase(nameof(Send_Idle_RunsImmediately), Send_Idle_RunsImmediately!);
		this.AddTestCase(nameof(Send_CancelledTurn_DoesNotDrainQueue), Send_CancelledTurn_DoesNotDrainQueue!);
	}

	[Doc("""
	閘門工具: Run 時先放行投遞者（讓它把訊息排進隊列）, 再等柵欄打開才回結果。
	用來穩定複現「輪在跑、佇列在排」的並發局面。
	""")
	]
	class GateTool : ITool {
		public ToolDef Def { get; set; } = new() {
			Name = "gate",
			Description = "測試用: 等柵欄的工具。",
		};

		public TaskCompletionSource ToolStarted { get; set; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public TaskCompletionSource Gate { get; set; } =
			new(TaskCreationOptions.RunContinuationsAsynchronously);

		public Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
			ToolStarted.TrySetResult();
			return Gate.Task.ContinueWith(_ => new ToolOut { Content = "gate open" }, Ct);
		}
	}

	public partial async Task<nil> Send_BusyNextStep_InsertedAfterTools(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gate = new GateTool();
		Env.Tools.All.Add(Gate);
		// 第一步: 調 gate（卡住）; 之後: 第一步收尾（回正文）; 第二步看到補充訊息後收尾。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "gate", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("ack"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var First = Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "main" }, EMsgSlot.NextTurn, null, CancellationToken.None
		);
		// 等第一步的工具真的開跑（此時輪在跑, 佔位生效）。
		await Gate.ToolStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

		// 忙時投遞 NextStep: 它會在本步工具結果之後進入當前輪。
		var Second = Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "extra instruction" }, EMsgSlot.NextStep, null, CancellationToken.None
		);
		// 給投遞者一瞬間入隊, 再放開工具。
		await Task.Delay(50);
		Gate.Gate.TrySetResult();

		var StopFirst = await First.WaitAsync(TimeSpan.FromSeconds(10));
		T(StopFirst == SvcStopReason.EndTurn, $"第一則應自然結束，實際 {StopFirst}");
		var StopSecond = await Second.WaitAsync(TimeSpan.FromSeconds(10));
		T(StopSecond == SvcStopReason.EndTurn, $"補充訊息那輪也應結束，實際 {StopSecond}");

		// 核心斷言: 補充訊息作爲 UserMsg 進入「同一輪」——日誌裏兩條 UserMsg 在同一個
		// TurnStart..TurnEnd 段內; 且第二步的請求歷史裏看得到它。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var UserMsgs = Evs.Where(x => x.Type == ESessEvType.UserMsg).ToList();
		T(UserMsgs.Count == 2, $"應有兩條用戶訊息（主＋補充），實際 {UserMsgs.Count}");
		T(Evs.Count(x => x.Type == ESessEvType.TurnStart) >= 1, "至少一個 TurnStart");
		T(UserMsgs[1].Text == "extra instruction", $"第二條應是補充訊息，實際 {UserMsgs[1].Text}");
		T(Env.Llm.Reqs.Count == 2, $"應恰兩次模型請求，實際 {Env.Llm.Reqs.Count}");
		var SecondReqTexts = Env.Llm.Reqs[1].Msgs
			.Where(m => m.Role == EMsgRole.User)
			.Select(m => m.Text ?? "")
			.ToList();
		T(
			SecondReqTexts.Any(x => x.Contains("extra instruction")),
			"第二步的模型請求應看得到補充訊息"
		);
		return NIL;
	}

	public partial async Task<nil> Send_BusyNextTurn_StartsNewTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gate = new GateTool();
		Env.Tools.All.Add(Gate);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "gate", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("first turn done"),
			EngineTestKit.ChunkDone("end_turn"),
		]);
		// NextTurn 那一輪的腳本: FakeLlm 腳本用完後重複最後一份, 故自然結束。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("second turn done"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var First = Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "main" }, EMsgSlot.NextTurn, null, CancellationToken.None
		);
		await Gate.ToolStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

		// 忙時投遞 NextTurn: 等當前輪結束後作爲新的一輪。
		var Second = Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "follow-up" }, EMsgSlot.NextTurn, null, CancellationToken.None
		);
		await Task.Delay(50);
		Gate.Gate.TrySetResult();

		await First.WaitAsync(TimeSpan.FromSeconds(10));
		var StopSecond = await Second.WaitAsync(TimeSpan.FromSeconds(10));
		T(StopSecond == SvcStopReason.EndTurn, $"後續輪應自然結束，實際 {StopSecond}");

		// 核心斷言: 兩條用戶訊息分屬兩個不同的輪。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var Turns = Evs.Count(x => x.Type == ESessEvType.TurnStart);
		var Ends = Evs.Count(x => x.Type == ESessEvType.TurnEnd);
		var UserMsgs = Evs.Where(x => x.Type == ESessEvType.UserMsg).ToList();
		T(Turns >= 2, $"NextTurn 訊息應開新輪（TurnStart≥2），實際 {Turns}");
		T(Ends >= 2, $"應有對應的 TurnEnd（≥2），實際 {Ends}");
		T(UserMsgs.Count == 2 && UserMsgs[1].Text == "follow-up", "兩條用戶訊息, 後一條是後續");
		return NIL;
	}

	public partial async Task<nil> Send_Idle_RunsImmediately(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("hi"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		// 空閒投遞: 等同 Prompt——立即開跑, 返回自己的停止原因。
		var Stop = await Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "hello" }, EMsgSlot.NextTurn, null, CancellationToken.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應立即開跑並結束，實際 {Stop}");
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs.Count(x => x.Type == ESessEvType.TurnStart) == 1, "應恰一輪");
		return NIL;
	}

	public partial async Task<nil> Send_CancelledTurn_DoesNotDrainQueue(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gate = new GateTool();
		Env.Tools.All.Add(Gate);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "gate", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var First = Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "main" }, EMsgSlot.NextTurn, null, CancellationToken.None
		);
		await Gate.ToolStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

		// 忙時投遞: 之後主輪會被取消——它不該被自動開跑。
		var Second = Env.Agent.Send(
			new PromptReq { SessId = Meta.Id, Text = "should not run" }, EMsgSlot.NextTurn, null, CancellationToken.None
		);
		await Task.Delay(50);
		Env.Agent.Cancel(Meta.Id);
		// 取消要能穿透卡住的工具: 柵欄先開, 取消令牌再收尾。
		Gate.Gate.TrySetResult();

		var StopFirst = await First.WaitAsync(TimeSpan.FromSeconds(10));
		T(StopFirst == SvcStopReason.Cancelled, $"主輪應以 cancelled 結束，實際 {StopFirst}");
		// 契約: 剩餘項以取消原因完成, 不投遞。
		var StopSecond = await Second.WaitAsync(TimeSpan.FromSeconds(10));
		T(StopSecond == SvcStopReason.Cancelled, $"佇列項應以 cancelled 完成，實際 {StopSecond}");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			!Evs.Any(x => x.Type == ESessEvType.UserMsg && x.Text == "should not run"),
			"取消的輪不該投遞佇列訊息"
		);
		return NIL;
	}
}
