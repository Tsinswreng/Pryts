namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件: 只放本分片用例的實現, 聲明見 TestEvBroadcast.ToolEv.cs。
public partial class TestEvBroadcast {

	public partial void RegisterToolEvReach() {
		this.AddTestCase(nameof(ToolEv_FollowReceivesWithinTurn), ToolEv_FollowReceivesWithinTurn!);
		this.AddTestCase(nameof(ToolEv_NullWriter_FallsBackToStore), ToolEv_NullWriter_FallsBackToStore!);
	}

	[Doc("""
	寫事件的假工具: Run 時經 Ctx.EvWriter 寫一條自帶標記的事件, 然後回成功。
	""")
	]
	class EvWritingTool : ITool {
		public ToolDef Def { get; set; } = new() {
			Name = "write_ev",
			Description = "測試用: 寫一條事件經引擎門面。",
		};

		public str Marker { get; set; } = "tool-ev-marker";

		public bool UsedWriter { get; set; }

		public Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
			var Writer = Ctx.EvWriter;
			if (Writer is not null) {
				UsedWriter = true;
				var Ev = SessEvMk.Mk(ESessEvType.Todo);
				Ev.Text = Marker;
				return Writer.WriteEv(Ev, Ct).ContinueWith(_ => new ToolOut { Content = "ok" });
			}
			// 門面缺席: 模擬舊行爲（只落盤）。此用例裏不該走到。
			return Task.FromResult(new ToolOut { Content = "no writer" });
		}
	}

	public partial async Task<nil> ToolEv_FollowReceivesWithinTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Tool = new EvWritingTool();
		Env.Tools.All.Add(Tool);
		// 腳本: 第一步要求工具, 第二步收尾。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "write_ev", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("done"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);

		// 訂閱者先掛上, 再跑輪——工具寫的事件要「輪內」就送到, 這正是功-2 修復的斷點。
		var Received = new List<SessEv>();
		var SawToolEv = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var FollowTask = Task.Run(async () => {
			await foreach (var Ev in Env.Agent.Follow(Meta.Id, CancellationToken.None)) {
				lock (Received) {
					Received.Add(Ev);
				}
				if (Ev.Type == ESessEvType.Todo && Ev.Text == Tool.Marker) {
					SawToolEv.TrySetResult(true);
				}
			}
		});

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "go" }, null, CancellationToken.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應自然結束，實際 {Stop}");
		T(Tool.UsedWriter, "工具應拿到引擎注入的事件門面");

		// 等訂閱者收到工具事件（Follow 是即時推送; 這裏只是收斂時序, 不靠輪詢）。
		var Got = await Task.WhenAny(SawToolEv.Task, Task.Delay(5000));
		T(ReferenceEquals(Got, SawToolEv.Task), "Follow 訂閱者應在輪內收到工具寫入的事件");

		// 落盤也要有: 廣播與日誌是同一條事件的兩面。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs.Any(x => x.Type == ESessEvType.Todo && x.Text == Tool.Marker), "事件也應落在日誌裏");

		// 結束訂閱, 讓 FollowTask 收尾。
		Env.Agent.Cancel(Meta.Id);
		await Task.WhenAny(FollowTask, Task.Delay(2000));
		return NIL;
	}

	public partial async Task<nil> ToolEv_NullWriter_FallsBackToStore(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 舊式工具: 不用門面, 直接經 Store 寫（等價於 EvWriter 爲 null 的降級路徑）。
		var Marker = "legacy-store-write";
		var Tool = new FakeTool {
			Def = new ToolDef { Name = "legacy_write", Description = "測試用: 直連存儲。" },
			Fn = async (Call, Ctx, Ct) => {
				var Ev = SessEvMk.Mk(ESessEvType.Todo);
				Ev.Text = Marker;
				await Env.Store.Append(Ctx.SessId, Ev, Ct);
				return new ToolOut { Content = "ok" };
			},
		};
		Env.Tools.All.Add(Tool);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "legacy_write", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("done"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "go" }, null, CancellationToken.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應自然結束，實際 {Stop}");

		// 降級路徑: 事件照樣落盤（日誌仍是唯一真相）; 廣播缺席是已知限制, 不在本用例斷言。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs.Any(x => x.Type == ESessEvType.Todo && x.Text == Marker), "直連存儲的事件也應落盤");
		return NIL;
	}
}
