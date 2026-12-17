namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件: 只放本分片用例的實現, 聲明見 TestEngineRetry.CfgQuery.cs。
public partial class TestEngineRetry {

	public partial void RegisterCfgAndQuery() {
		this.AddTestCase(nameof(SetCwd_WritesCfgChangeEv), SetCwd_WritesCfgChangeEv!);
		this.AddTestCase(nameof(FindLastUserMsg_LocatesForFork), FindLastUserMsg_LocatesForFork!);
		this.AddTestCase(nameof(IsTurnRunning_TracksOccupancy), IsTurnRunning_TracksOccupancy!);
		this.AddTestCase(nameof(ImageCap_RejectedBeforeRequest), ImageCap_RejectedBeforeRequest!);
	}

	public partial async Task<nil> SetCwd_WritesCfgChangeEv(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var NewCwd = Path.Combine(Env.BaseDir, "elsewhere");
		Directory.CreateDirectory(NewCwd);

		await Env.Agent.SetCwd(Meta.Id, NewCwd, CancellationToken.None);

		// 中繼資料與事件都要落到新目錄; 事件攜帶新 Cwd 值。
		var After = await Env.Store.Get(Meta.Id, CancellationToken.None);
		T(After?.Cwd == NewCwd, $"中繼資料應更新，實際 {After?.Cwd}");
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var Cfg = Evs.FirstOrDefault(x => x.Type == ESessEvType.CfgChange);
		T(Cfg is not null, "應追加 CfgChange 事件");
		T(Cfg!.Cwd == NewCwd, $"事件應攜帶新 Cwd，實際 {Cfg.Cwd}");

		// 同值再切: 不追加第二條（日誌裏的變更必須是真的變更）。
		await Env.Agent.SetCwd(Meta.Id, NewCwd, CancellationToken.None);
		var Evs2 = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs2.Count(x => x.Type == ESessEvType.CfgChange) == 1, "同值不應重複記事件");
		return NIL;
	}

	public partial async Task<nil> FindLastUserMsg_LocatesForFork(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("r1"),
			EngineTestKit.ChunkDone("end_turn"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("r2"),
			EngineTestKit.ChunkDone("end_turn"),
		]);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		await Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "q1" }, null, CancellationToken.None);
		await Env.Agent.Prompt(new PromptReq { SessId = Meta.Id, Text = "q2" }, null, CancellationToken.None);

		var Loc = await Env.Agent.FindLastUserMsg(Meta.Id, CancellationToken.None);

		T(Loc is not null, "應定位到最後一條用戶訊息");
		T(Loc!.UserEv.Text == "q2", $"應是第二條提問，實際 {Loc.UserEv.Text}");
		T(!str.IsNullOrWhiteSpace(Loc.PrevEvId), "應給出前一條事件 id（分叉截止點）");
		// 用給出的截止點分叉: 新會話的日誌應含 q1 與 r1, 不含 q2。
		var Forked = await Env.Agent.Fork(Meta.Id, Loc.PrevEvId, CancellationToken.None);
		var ForkEvs = await EngineTestKit.ReadAll(Env.Store, Forked.Id);
		var ForkUsers = ForkEvs.Where(x => x.Type == ESessEvType.UserMsg).Select(x => x.Text).ToList();
		T(ForkUsers.Contains("q1") && !ForkUsers.Contains("q2"), "分叉應保留 q1、去掉 q2");

		// 無用戶訊息的會話回 null。
		var Empty = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		T(await Env.Agent.FindLastUserMsg(Empty.Id, CancellationToken.None) is null, "無用戶訊息應回 null");
		return NIL;
	}

	public partial async Task<nil> IsTurnRunning_TracksOccupancy(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 「卡住直到放行」的佔位工具: 讓輪停在工具執行中, 觀察佔位狀態。
		var Started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var Release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var Holder = new FakeTool {
			Def = new ToolDef { Name = "hold", Description = "測試用: 佔住一步。" },
			Fn = (_, _, Ct) => {
				Started.TrySetResult();
				return Release.Task.ContinueWith(_ => new ToolOut { Content = "released" }, Ct);
			},
		};
		Env.Tools.All.Add(Holder);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkTool(0, "call-1", "hold", "{}"),
			EngineTestKit.ChunkDone("tool_calls"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("done"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		T(!Env.Agent.IsTurnRunning(Meta.Id), "開跑前應爲不在跑");

		var Turn = Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "go" }, null, CancellationToken.None
		);
		await Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
		T(Env.Agent.IsTurnRunning(Meta.Id), "工具執行中應爲在跑");

		Release.SetResult();
		var Stop = await Turn.WaitAsync(TimeSpan.FromSeconds(10));
		T(Stop == SvcStopReason.EndTurn, $"應正常結束，實際 {Stop}");
		T(!Env.Agent.IsTurnRunning(Meta.Id), "結束後應爲不在跑");
		return NIL;
	}

	public partial async Task<nil> ImageCap_RejectedBeforeRequest(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 接上能力來源: fake-model 不支援圖片。
		Env.Agent.ModelCaps = new FakeModelCaps([
			new ModelCap { Id = "fake-model", SupportsTools = true, SupportsImages = false },
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("never"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		// 帶圖提示: 引擎應在打模型之前回絕, 拋鍵化的 AgentStateErr。
		AgentStateErr? Ex = null;
		try {
			_ = await Env.Agent.Prompt(
				new PromptReq {
					SessId = Meta.Id,
					Text = "look",
					Images = [new ImgIn { MediaType = "image/png", Base64 = "iVBORw0KGgo=" }],
				},
				null, CancellationToken.None
			);
		}
		catch (AgentStateErr E) {
			Ex = E;
		}
		T(Ex is not null, "不支援圖片的模型應回絕帶圖提示");
		T(Ex?.Key == "Error/Agent/ModelNoImages__", $"鍵應爲 Error/Agent/ModelNoImages__，實際 {Ex?.Key}");
		T(Env.Llm.Reqs.Count == 0, "不該打到模型");
		return NIL;
	}

	[Doc("測試用能力來源: 一張固定表。")]
	class FakeModelCaps : IModelCapSrc {
		readonly Dictionary<str, ModelCap> Table;

		public FakeModelCaps(IList<ModelCap> Caps) {
			Table = Caps.ToDictionary(x => x.Id, x => x, StringComparer.Ordinal);
		}

		public ModelCap? Find(str Model) {
			return Table.TryGetValue(Model, out var Cap) ? Cap : null;
		}
	}
}
