namespace Pryts.Test.Agent.Session;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Pryts.Test.Agent.Engine;
using Tsinswreng.CsTreeTest;

// 實現文件：只放 TestRewind 分片的實現，聲明見 TestRewind.cs。

public partial class TestRewind {
	public partial void RegisterRewind() {
		this.AddTestCase(nameof(Store_TruncateBefore_KeepsPrefix), Store_TruncateBefore_KeepsPrefix!);
		this.AddTestCase(nameof(Store_TruncateBefore_UnknownId_NoChange), Store_TruncateBefore_UnknownId_NoChange!);
		this.AddTestCase(nameof(Store_DeleteRange_RemovesOnlyRange), Store_DeleteRange_RemovesOnlyRange!);
		this.AddTestCase(nameof(Agent_Rewind_CancelsRunningTurn), Agent_Rewind_CancelsRunningTurn!);
		this.AddTestCase(nameof(Agent_Rewind_TruncatesHistory), Agent_Rewind_TruncatesHistory!);
		this.AddTestCase(nameof(Agent_DeleteTurn_RemovesOnlyThatTurn), Agent_DeleteTurn_RemovesOnlyThatTurn!);
		this.AddTestCase(nameof(Agent_DeleteTurn_NotTurnStart_Throws), Agent_DeleteTurn_NotTurnStart_Throws!);
		this.AddTestCase(nameof(Agent_DeleteTurn_MissingEnd_StopsBeforeNextTurn), Agent_DeleteTurn_MissingEnd_StopsBeforeNextTurn!);
		this.AddTestCase(nameof(Agent_DeleteTurn_MissingEnd_LastTurn_RemovesToEnd), Agent_DeleteTurn_MissingEnd_LastTurn_RemovesToEnd!);
		this.AddTestCase(nameof(Agent_CancelAndWaitIdle_Timeout), Agent_CancelAndWaitIdle_Timeout!);
		this.AddTestCase(nameof(Agent_RewindTurn_RemovesTurnStart), Agent_RewindTurn_RemovesTurnStart!);
		this.AddTestCase(nameof(Agent_RewindTurn_UnknownStart_Throws), Agent_RewindTurn_UnknownStart_Throws!);
	}

	public partial async Task<nil> Store_TruncateBefore_KeepsPrefix(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var A = SessEvMk.UserMsg("A");
		var B = SessEvMk.AssistantMsg("B", null, "m");
		var C = SessEvMk.UserMsg("C");
		await Env.Store.Append(Meta.Id, A, CT.None);
		await Env.Store.Append(Meta.Id, B, CT.None);
		await Env.Store.Append(Meta.Id, C, CT.None);

		var Before = await Env.Store.Get(Meta.Id, CT.None);
		// 讓 UpdatedAt 有機會前進; 同一毫秒內改寫不該被誤判成「沒更新」。
		await Task.Delay(5);
		var Ok = await Env.Store.TruncateBefore(Meta.Id, C.Id, CT.None);
		T(Ok, "存在的事件 id 應截斷成功");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,UserMsg,AssistantMsg"
			, $"截斷後應只剩前段，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		T(Evs[^1].Id == B.Id, "最後一條應是分界事件之前的那一條");

		var After = await Env.Store.Get(Meta.Id, CT.None);
		T(After!.UpdatedAt > Before!.UpdatedAt, "截斷後 UpdatedAt 應更新");
		return NIL;
	}

	public partial async Task<nil> Store_TruncateBefore_UnknownId_NoChange(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("A"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("B"), CT.None);
		var Before = await EngineTestKit.ReadAll(Env.Store, Meta.Id);

		var Ok = await Env.Store.TruncateBefore(Meta.Id, SessEvMk.NewId(), CT.None);
		T(!Ok, "找不到分界事件時應回 false");

		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(After.Count == Before.Count, "找不到事件時日誌不該被改動");
		T(After[^1].Id == Before[^1].Id, "最後一條事件應保持不變");
		return NIL;
	}

	public partial async Task<nil> Store_DeleteRange_RemovesOnlyRange(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var StartA = SessEvMk.TurnStart();
		var UserA = SessEvMk.UserMsg("A");
		var EndA = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		var StartB = SessEvMk.TurnStart();
		var UserB = SessEvMk.UserMsg("B");
		var EndB = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		foreach (var Ev in new[] { StartA, UserA, EndA, StartB, UserB, EndB }) {
			await Env.Store.Append(Meta.Id, Ev, CT.None);
		}

		var Ok = await Env.Store.DeleteRange(Meta.Id, StartA.Id, EndA.Id, CT.None);
		T(Ok, "頭尾都存在時應刪除成功");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,TurnStart,UserMsg,TurnEnd"
			, $"只該刪掉第一輪，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		T(Evs[1].Id == StartB.Id, "第二輪的 TurnStart 應保留");
		T(Evs[^1].Id == EndB.Id, "第二輪的 TurnEnd 應保留");
		return NIL;
	}

	public partial async Task<nil> Agent_Rewind_CancelsRunningTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Agent.TitleGen = null;
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 先跑完一輪，建立可信的歷史基線。
		Env.Llm.Scripts.Enqueue([EngineTestKit.ChunkText("one"), EngineTestKit.ChunkDone("stop")]);
		var Stop1 = await Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "first" }, null, CT.None);
		T(Stop1 == SvcStopReason.EndTurn, $"第一輪應正常結束，實際 {Stop1}");
		var BaseEvs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var BaseCount = BaseEvs.Count;

		// 2: 第二輪卡在串流中，Rewind 才會有「在跑的輪」可取消。
		Env.Llm.HoldAfterChunks = true;
		Env.Llm.Scripts.Enqueue([EngineTestKit.ChunkText("two")]);
		var Turn2 = Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "second" }, null, CT.None);

		str? Start2 = null;
		for (var I = 0; I < 300 && Start2 is null; I++) {
			var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
			if (Evs.Count > BaseCount) {
				for (var J = Evs.Count - 1; J >= BaseCount; J--) {
					if (Evs[J].Type == ESessEvType.TurnStart) {
						Start2 = Evs[J].Id;
						break;
					}
				}
			}
			if (Start2 is null) {
				await Task.Delay(10);
			}
		}
		T(Start2 is not null, "應能在日誌裡等到第二輪的 TurnStart");

		// 3: 改寫會先取消並等收尾。
		await Env.Agent.Rewind(Meta.Id, Start2!, CT.None);
		var Stop2 = await Turn2;
		T(Stop2 == SvcStopReason.Cancelled, $"被改寫的輪應以 cancelled 收尾，實際 {Stop2}");

		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(After.Count == BaseCount, $"截斷後事件數應回到基線，實際 {After.Count}");
		T(!After.Any(x => x.Id == Start2), "第二輪的事件應全部消失");
		return NIL;
	}

	public partial async Task<nil> Agent_Rewind_TruncatesHistory(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Agent.TitleGen = null;
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		Env.Llm.Scripts.Enqueue([EngineTestKit.ChunkText("one"), EngineTestKit.ChunkDone("stop")]);
		await Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "first" }, null, CT.None);
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var UserEv = Evs.First(x => x.Type == ESessEvType.UserMsg);

		// 1: 截到用戶訊息之前: 只剩 SessMeta 與 TurnStart 之類的前段。
		await Env.Agent.Rewind(Meta.Id, UserEv.Id, CT.None);
		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(!After.Any(x => x.Id == UserEv.Id), "分界事件本身應被移除");
		T(!After.Any(x => x.Type == ESessEvType.AssistantMsg), "分界之後的助手訊息也應消失");

		// 2: 不存在的 id 要回明確錯誤, 不是靜默。
		var Threw = false;
		try {
			await Env.Agent.Rewind(Meta.Id, SessEvMk.NewId(), CT.None);
		}
		catch (ArgumentException) {
			Threw = true;
		}
		T(Threw, "未知事件 id 應拋 ArgumentException");
		return NIL;
	}

	public partial async Task<nil> Agent_DeleteTurn_RemovesOnlyThatTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var StartA = SessEvMk.TurnStart();
		var UserA = SessEvMk.UserMsg("A");
		var EndA = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		var StartB = SessEvMk.TurnStart();
		var UserB = SessEvMk.UserMsg("B");
		var EndB = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		foreach (var Ev in new[] { StartA, UserA, EndA, StartB, UserB, EndB }) {
			await Env.Store.Append(Meta.Id, Ev, CT.None);
		}

		await Env.Agent.DeleteTurn(Meta.Id, StartA.Id, CT.None);
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,TurnStart,UserMsg,TurnEnd"
			, $"應只刪第一輪，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		T(Evs[1].Id == StartB.Id && Evs[^1].Id == EndB.Id, "第二輪應完整保留");
		return NIL;
	}

	public partial async Task<nil> Agent_DeleteTurn_NotTurnStart_Throws(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var User = SessEvMk.UserMsg("A");
		await Env.Store.Append(Meta.Id, User, CT.None);
		var Before = await EngineTestKit.ReadAll(Env.Store, Meta.Id);

		var Threw = false;
		try {
			await Env.Agent.DeleteTurn(Meta.Id, User.Id, CT.None);
		}
		catch (ArgumentException) {
			Threw = true;
		}
		T(Threw, "不是 TurnStart 的事件應拋 ArgumentException");
		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(After.Count == Before.Count, "拋錯時日誌不該被改動");
		return NIL;
	}

	public partial async Task<nil> Agent_DeleteTurn_MissingEnd_StopsBeforeNextTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var StartA = SessEvMk.TurnStart();
		var UserA = SessEvMk.UserMsg("A");
		var StartB = SessEvMk.TurnStart();
		var UserB = SessEvMk.UserMsg("B");
		var EndB = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		// 第一輪沒有 TurnEnd：模擬工具卡住或進程崩潰。
		foreach (var Ev in new[] { StartA, UserA, StartB, UserB, EndB }) {
			await Env.Store.Append(Meta.Id, Ev, CT.None);
		}

		await Env.Agent.DeleteTurn(Meta.Id, StartA.Id, CT.None);

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,TurnStart,UserMsg,TurnEnd"
			, $"只該刪掉第一輪，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		T(Evs[1].Id == StartB.Id, "下一輪的 TurnStart 必須保留");
		T(Evs[^1].Id == EndB.Id, "下一輪的 TurnEnd 必須保留");
		return NIL;
	}

	public partial async Task<nil> Agent_DeleteTurn_MissingEnd_LastTurn_RemovesToEnd(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var StartA = SessEvMk.TurnStart();
		var UserA = SessEvMk.UserMsg("A");
		// 只有一輪、且沒有 TurnEnd：應刪到日誌結尾。
		await Env.Store.Append(Meta.Id, StartA, CT.None);
		await Env.Store.Append(Meta.Id, UserA, CT.None);

		await Env.Agent.DeleteTurn(Meta.Id, StartA.Id, CT.None);

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta"
			, $"最後一輪沒有 TurnEnd 時應刪到結尾，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		return NIL;
	}

	public partial async Task<nil> Agent_CancelAndWaitIdle_Timeout(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Agent.TitleGen = null;
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 卡住的工具：故意不理會取消令牌，模擬「引擎叫不停」。
		var Started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "stuck", Description = "卡住" },
			Fn = async (Call, Ctx, Token) => {
				Started.TrySetResult();
				await Release.Task;
				return new ToolOut { Content = "released" };
			},
		});
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "c1", "stuck", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);

		var Turn = Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "跑" }, null, CT.None);
		await Started.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var Start = Evs.First(x => x.Type == ESessEvType.TurnStart);

		// 2: 把等待上限調小；改寫應回「仍在執行」而不是永遠等。
		Env.Agent.TurnWaitTimeout = TimeSpan.FromMilliseconds(100);
		var Threw = false;
		try {
			await Env.Agent.Rewind(Meta.Id, Start.Id, CT.None);
		}
		catch (InvalidOperationException Ex) {
			Threw = Ex.Message.Contains("仍在執行", StringComparison.Ordinal);
		}
		T(Threw, "等收尾逾時應拋出可直接顯示的 InvalidOperationException");

		// 3: 放行卡住的工具，讓本輪收尾；否則用例結束時會留下未完成的任務。
		Release.TrySetResult();
		await Turn.WaitAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
		return NIL;
	}

	public partial async Task<nil> Agent_RewindTurn_RemovesTurnStart(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var StartA = SessEvMk.TurnStart();
		var UserA = SessEvMk.UserMsg("A");
		var EndA = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		var StartB = SessEvMk.TurnStart();
		var UserB = SessEvMk.UserMsg("B");
		var EndB = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		foreach (var Ev in new[] { StartA, UserA, EndA, StartB, UserB, EndB }) {
			await Env.Store.Append(Meta.Id, Ev, CT.None);
		}

		await Env.Agent.RewindTurn(Meta.Id, StartA.Id, CT.None);

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,TurnStart,UserMsg,TurnEnd"
			, $"只該刪掉第一輪，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		T(!Evs.Any(x => x.Id == StartA.Id), "被刪那一輪的 TurnStart 不該留在日誌裡");
		T(Evs[1].Id == StartB.Id && Evs[^1].Id == EndB.Id, "第二輪應完整保留");
		return NIL;
	}

	public partial async Task<nil> Agent_RewindTurn_UnknownStart_Throws(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("A"), CT.None);
		var Before = await EngineTestKit.ReadAll(Env.Store, Meta.Id);

		var Threw = false;
		try {
			await Env.Agent.RewindTurn(Meta.Id, SessEvMk.NewId(), CT.None);
		}
		catch (ArgumentException) {
			Threw = true;
		}
		T(Threw, "找不到該輪時應拋 ArgumentException");
		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(After.Count == Before.Count, "拋錯時日誌不該被改動");
		return NIL;
	}
}
