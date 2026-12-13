using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 實現文件：只放 TestAgentLoop 分片的實現，聲明見 TestAgentLoop.cs。

public partial class TestAgentEngine {
	public partial void RegisterAgentLoop() {
		this.AddTestCase(nameof(Agent_SingleStep_EndTurn), Agent_SingleStep_EndTurn!);
		this.AddTestCase(nameof(Agent_ToolRound_MultiStep), Agent_ToolRound_MultiStep!);
		this.AddTestCase(nameof(Agent_ToolFailure_Backfilled), Agent_ToolFailure_Backfilled!);
		this.AddTestCase(nameof(Agent_Cancel_MidStream), Agent_Cancel_MidStream!);
		this.AddTestCase(nameof(Agent_MaxSteps_Stops), Agent_MaxSteps_Stops!);
		this.AddTestCase(nameof(Agent_Reentrancy_Rejected), Agent_Reentrancy_Rejected!);
		this.AddTestCase(nameof(Agent_PermMode_SeenByTool), Agent_PermMode_SeenByTool!);
		this.AddTestCase(nameof(Agent_Follow_ReplaysThenStreams), Agent_Follow_ReplaysThenStreams!);
	}

	public partial async Task<nil> Agent_SingleStep_EndTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 一次請求、兩段正文、一段用量、正常結束。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("你"),
			EngineTestKit.ChunkText("好"),
			EngineTestKit.ChunkUsage(12, 3, 1),
			EngineTestKit.ChunkDone("stop"),
		]);

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "嗨" },
			Env.Sink,
			CT.None
		);

		// 2: 停止原因與日誌事件序列。
		T(Stop == SvcStopReason.EndTurn, $"應為 end_turn，實際 {Stop}");
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			// 系統提示在第一步組請求時寫入，故排在 UserMsg 之後、AssistantMsg 之前。
			EngineTestKit.TypeSeq(Evs) == "SessMeta,TurnStart,UserMsg,SystemPrompt,AssistantMsg,Usage,TurnEnd",
			$"事件序列不對：{EngineTestKit.TypeSeq(Evs)}"
		);

		// 3: 最終 AssistantMsg 是完整正文，不是增量碎片。
		var Asst = Evs.First(x => x.Type == ESessEvType.AssistantMsg);
		T(Asst.Text == "你好", $"AssistantMsg 應為完整正文，實際 '{Asst.Text}'");
		T(Asst.Model == "fake-model", "AssistantMsg 應記下本次用的模型");

		var Usage = Evs.First(x => x.Type == ESessEvType.Usage);
		T(Usage.InTokens == 12 && Usage.OutTokens == 3 && Usage.CacheHitTokens == 1, "用量應原樣記下");

		// 4: 增量只走接收端，且順序是 start→text→text→end。
		var DeltaKinds = Env.Sink.Deltas.Select(x => x.Kind).ToList();
		T(DeltaKinds.First() == EAgentDeltaKind.AssistantStart, "第一條增量應是開始");
		T(DeltaKinds.Last() == EAgentDeltaKind.AssistantEnd, "最後一條增量應是結束");
		T(
			Env.Sink.Deltas.Count(x => x.Kind == EAgentDeltaKind.Text) == 2,
			"應收到 2 條正文增量"
		);
		T(
			Env.Sink.Deltas.Where(x => x.Kind == EAgentDeltaKind.Text).Select(x => x.Text).Aggregate("", (a, b) => a + b) == "你好",
			"增量拼起來應等於完整正文"
		);

		// 5: 接收端收到的事件與日誌一致（SessMeta 是建立時寫的，不經本輪）。
		// SessMeta 與 SystemPrompt 不經接收端（前者建立時寫、後者只進日誌），故要扣掉。
		var ExpectedSink = Evs.Count(x => x.Type is not (ESessEvType.SessMeta or ESessEvType.SystemPrompt));
		T(Env.Sink.Evs.Count == ExpectedSink, $"接收端應收到 {ExpectedSink} 條事件，實際 {Env.Sink.Evs.Count}");

		// 6: 這一輪結束後，下一輪看到的歷史是用戶訊息＋已提交的助手回覆。
		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 2, $"投影歷史應有 2 條（用戶＋助手），實際 {Hist.Count}");
		T(Hist[0].Role == EMsgRole.User && Hist[0].Text == "嗨", "第一條應是用戶訊息");
		T(Hist[1].Role == EMsgRole.Assistant && Hist[1].Text == "你好", "第二條應是本輪完整回覆");
		return NIL;
	}

	public partial async Task<nil> Agent_ToolRound_MultiStep(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 假工具把參數原樣回顯，方便斷言「參數碎片有被拼起來」。
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "echo", Description = "回聲" },
			Fn = (Call, _, _) => Task.FromResult(new ToolOut { Content = "echo:" + Call.ArgsJson }),
		});

		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "c1", "echo", "{\"x\":"),
			EngineTestKit.ChunkTool(0, null, null, "1}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("完成"),
			EngineTestKit.ChunkDone("stop"),
		]);

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "跑一下工具" },
			Env.Sink,
			CT.None
		);

		// 2: 兩步：第一步要求工具，第二步收尾。
		T(Stop == SvcStopReason.EndTurn, $"應為 end_turn，實際 {Stop}");
		T(Env.Llm.Reqs.Count == 2, $"應有 2 次模型請求，實際 {Env.Llm.Reqs.Count}");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			// 兩個步驟的系統提示可能因「環境事實」的秒數相同而只寫一條，故比對時濾掉它。
			EngineTestKit.TypeSeq(Evs.Where(x => x.Type != ESessEvType.SystemPrompt).ToList())
				== "SessMeta,TurnStart,UserMsg,AssistantMsg,ToolCall,ToolResult,AssistantMsg,TurnEnd",
			$"事件序列不對：{EngineTestKit.TypeSeq(Evs)}"
		);

		var CallEv = Evs.First(x => x.Type == ESessEvType.ToolCall);
		T(CallEv.ToolCallId == "c1" && CallEv.ToolName == "echo", "ToolCall 事件的 id 與名稱應保留");
		T(CallEv.ArgsJson == "{\"x\":1}", $"參數碎片應拼成完整 JSON，實際 '{CallEv.ArgsJson}'");

		var ResultEv = Evs.First(x => x.Type == ESessEvType.ToolResult);
		T(ResultEv.Result == "echo:{\"x\":1}", $"工具結果應原樣回填，實際 '{ResultEv.Result}'");
		T(ResultEv.IsError == false, "成功的工具不該標成失敗");

		// 3: 第二次請求的歷史必須包含助手訊息（帶 ToolCalls）與工具結果，
		//    否則供應商會認為 tool_call 沒有對應結果，直接拒絕請求。
		var Second = Env.Llm.Reqs[1];
		T(Second.Msgs.Count == 4, $"第二次請求應有 4 條訊息，實際 {Second.Msgs.Count}");
		T(Second.Msgs[0].Role == EMsgRole.System, "第一條應是系統提示");
		T(Second.Msgs[1].Role == EMsgRole.User, "第二條應是用戶訊息");
		T(Second.Msgs[2].Role == EMsgRole.Assistant, "第三條應是助手訊息");
		T(Second.Msgs[2].ToolCalls is { Count: 1 }, "助手訊息應帶 1 個工具調用");
		T(Second.Msgs[3].Role == EMsgRole.Tool, "第四條應是工具結果");
		T(Second.Msgs[3].ToolCallId == "c1", "工具結果應以 ToolCallId 對回調用");
		T(Second.Msgs[3].ToolContent == "echo:{\"x\":1}", "工具結果正文應一致");
		return NIL;
	}

	public partial async Task<nil> Agent_ToolFailure_Backfilled(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 工具回報可預期的失敗（不是拋例外）。
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "boom", Description = "一定失敗" },
			Fn = (_, _, _) => Task.FromResult(new ToolOut { Content = "參數不合法：缺少 x", IsError = true }),
		});
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "c9", "boom", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("我看懂了錯誤，換個做法"),
			EngineTestKit.ChunkDone("stop"),
		]);

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "試試看" },
			Env.Sink,
			CT.None
		);

		// 2: 失敗不中斷整輪：仍然走到第二步並自然結束。
		T(Stop == SvcStopReason.EndTurn, $"工具失敗不該讓整輪失敗，實際 {Stop}");
		T(Env.Llm.Reqs.Count == 2, "失敗之後應繼續下一步");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var ResultEv = Evs.First(x => x.Type == ESessEvType.ToolResult);
		T(ResultEv.IsError == true, "失敗的工具結果必須標成錯誤");
		T(
			(ResultEv.Result ?? "").Contains("參數不合法", StringComparison.Ordinal),
			"工具的錯誤說明應原樣回填給模型"
		);

		// 3: 失敗結果也要進第二次請求，模型才看得到錯誤。
		var Second = Env.Llm.Reqs[1];
		T(
			Second.Msgs.Any(x => x.Role == EMsgRole.Tool && x.IsToolError == true),
			"第二次請求應帶失敗的工具結果"
		);
		return NIL;
	}

	public partial async Task<nil> Agent_Cancel_MidStream(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 先吐一段正文，然後掛住不結束，等外面取消。
		Env.Llm.HoldAfterChunks = true;
		Env.Llm.Scripts.Enqueue([EngineTestKit.ChunkText("部分")]);

		var TaskPrompt = Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "開始吧" },
			Env.Sink,
			CT.None
		);

		// 2: 等到正文增量真的到了才取消，避免取消發生在串流開始之前。
		await Env.Sink.FirstText.Task.WaitAsync(TimeSpan.FromSeconds(10));
		Env.Agent.Cancel(Meta.Id);

		var Stop = await TaskPrompt.WaitAsync(TimeSpan.FromSeconds(10));

		// 3: 停止原因與日誌：取消也要留下完整的輪次邊界。
		T(Stop == SvcStopReason.Cancelled, $"應為 cancelled，實際 {Stop}");
		T(Env.Llm.CancelledCount >= 1, "串流應被真正打斷");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,TurnStart,UserMsg,SystemPrompt,Err,TurnEnd",
			$"取消後的事件序列不對：{EngineTestKit.TypeSeq(Evs)}"
		);
		T(Evs.First(x => x.Type == ESessEvType.TurnEnd).StopReason == SvcStopReason.Cancelled, "TurnEnd 應記 cancelled");
		T(!Evs.Any(x => x.Type == ESessEvType.AssistantMsg), "取消的內容不該提交成 AssistantMsg");

		// 4: 已生成的文字留在 Err 事件（界面可見），但不進模型歷史。
		var ErrEv = Evs.First(x => x.Type == ESessEvType.Err);
		T(ErrEv.Text == "部分", $"取消前生成的文字應留在日誌，實際 '{ErrEv.Text}'");
		T(!str.IsNullOrWhiteSpace(ErrEv.ErrMsg), "Err 應有可讀的訊息");

		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 1 && Hist[0].Role == EMsgRole.User, "取消後歷史應只有用戶訊息");
		return NIL;
	}

	public partial async Task<nil> Agent_MaxSteps_Stops(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv(MaxSteps: 2);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 模型每步都要求工具，永遠不肯收尾；腳本用完會重複最後一份。
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "echo", Description = "回聲" },
			Fn = (_, _, _) => Task.FromResult(new ToolOut { Content = "ok" }),
		});
		Env.Llm.LastScript = [
			EngineTestKit.ChunkTool(0, "c1", "echo", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		];

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "一直做" },
			Env.Sink,
			CT.None
		);

		// 2: 停在 MaxSteps，且只跑了那麼多步。
		T(Stop == SvcStopReason.MaxSteps, $"應為 max_steps，實際 {Stop}");
		T(Env.Llm.Reqs.Count == 2, $"應正好請求 2 次，實際 {Env.Llm.Reqs.Count}");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			Evs.Count(x => x.Type == ESessEvType.ToolCall) == 2,
			"應有 2 次工具調用"
		);
		T(
			Evs.Count(x => x.Type == ESessEvType.ToolResult) == 2,
			"每次調用都應有結果，不能留下空洞"
		);
		T(Evs.Last().Type == ESessEvType.TurnEnd, "最後一條應是 TurnEnd");
		T(Evs.Last().StopReason == SvcStopReason.MaxSteps, "TurnEnd 應記 max_steps");
		return NIL;
	}

	public partial async Task<nil> Agent_Reentrancy_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 讓第一輪停在串流中途。
		Env.Llm.HoldAfterChunks = true;
		Env.Llm.Scripts.Enqueue([EngineTestKit.ChunkText("x")]);
		var Req = new PromptReq { SessId = Meta.Id, Text = "第一輪" };
		var FirstRun = Env.Agent.Prompt(Req, Env.Sink, CT.None);
		await Env.Sink.FirstText.Task.WaitAsync(TimeSpan.FromSeconds(10));

		// 2: 同一會話再發一輪必須被拒，而且是立即拒絕（不是排隊）。
		var Threw = false;
		try {
			await Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "第二輪" }, null, CT.None);
		}
		catch (InvalidOperationException) {
			Threw = true;
		}
		T(Threw, "重入應拋 InvalidOperationException");

		// 3: 收尾：取消第一輪，避免測試留下未完成的任務。
		Env.Agent.Cancel(Meta.Id);
		var Stop = await FirstRun.WaitAsync(TimeSpan.FromSeconds(10));
		T(Stop == SvcStopReason.Cancelled, "第一輪應因取消而結束");

		// 4: 被拒的那一輪不該留下任何事件（連 UserMsg 都不該有）。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			Evs.Count(x => x.Type == ESessEvType.UserMsg) == 1,
			"被拒絕的第二輪不該寫入用戶訊息"
		);
		return NIL;
	}

	public partial async Task<nil> Agent_PermMode_SeenByTool(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv(Perm: EPermMode.ReadOnly);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		EPermMode? Seen = null;
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "echo", Description = "回聲" },
			Fn = (_, Ctx, _) => {
				Seen = Ctx.Perm;
				return Task.FromResult(new ToolOut { Content = "ok" });
			},
		});
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "c1", "echo", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("好"),
			EngineTestKit.ChunkDone("stop"),
		]);

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "跑工具" },
			Env.Sink,
			CT.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應為 end_turn，實際 {Stop}");
		T(Seen == EPermMode.ReadOnly, $"工具應看到只讀模式，實際 {Seen}");
		return NIL;
	}

	public partial async Task<nil> Agent_Follow_ReplaysThenStreams(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("跟隨測試"),
			EngineTestKit.ChunkDone("stop"),
		]);

		// 1: 先用一個任務開始跟隨；它會先回放 SessMeta，再等本輪事件。
		var Collected = new List<SessEv>();
		using var Cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		var FollowTask = Task.Run(async () => {
			await foreach (var Ev in Env.Agent.Follow(Meta.Id, Cts.Token)) {
				lock (Collected) {
					Collected.Add(Ev);
				}
				if (Ev.Type == ESessEvType.TurnEnd) {
					return;
				}
			}
		});

		// 2: 跑一輪；跟隨端應在事件落盤後收到同一批。
		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "開始" },
			Env.Sink,
			CT.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應為 end_turn，實際 {Stop}");
		await FollowTask.WaitAsync(TimeSpan.FromSeconds(10));

		List<SessEv> Got;
		lock (Collected) {
			Got = [.. Collected];
		}
		T(Got.Count >= 4, $"跟隨端應收到至少 4 條事件，實際 {Got.Count}");
		T(Got[0].Type == ESessEvType.SessMeta, "跟隨應先回放已有事件");
		T(
			Got.Any(x => x.Type == ESessEvType.UserMsg),
			"跟隨端應收到本輪的用戶訊息"
		);
		T(
			Got.Any(x => x.Type == ESessEvType.AssistantMsg && x.Text == "跟隨測試"),
			"跟隨端應收到完整的助手回覆"
		);
		T(Got.Last().Type == ESessEvType.TurnEnd, "跟隨串流應以 TurnEnd 收尾");
		return NIL;
	}
}
