namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件: 只放本分片用例的實現, 聲明見 TestTitleGen.GenTitle.cs。
public partial class TestTitleGen {

	public partial void RegisterGenTitle() {
		this.AddTestCase(nameof(Title_FirstTurn_GeneratesAndSaves), Title_FirstTurn_GeneratesAndSaves!);
		this.AddTestCase(nameof(Title_SecondTurn_Skips), Title_SecondTurn_Skips!);
		this.AddTestCase(nameof(Title_EmptyOutput_KeepsEmpty), Title_EmptyOutput_KeepsEmpty!);
		this.AddTestCase(nameof(Title_ModelError_ReturnsNull), Title_ModelError_ReturnsNull!);
		this.AddTestCase(nameof(Title_HasTitle_NoModelCall), Title_HasTitle_NoModelCall!);
		this.AddTestCase(nameof(Title_UsesSessionModel), Title_UsesSessionModel!);
	}

	[Doc("直接組一個要被測的 SvcTitleGen（引擎環境提供存儲／假模型／配置）。")]
	static SvcTitleGen MkGen(EngineEnv Env) {
		return new SvcTitleGen(Env.Store, Env.Llm, Env.Cfg);
	}

	[Doc("往會話日誌手工鋪一輪最小事件（用戶訊息＋助手回覆＋TurnEnd）。")]
	static async Task AppendOneTurn(EngineEnv Env, str SessId, str UserText, str ReplyText) {
		await Env.Store.Append(SessId, SessEvMk.TurnStart(), CancellationToken.None);
		await Env.Store.Append(SessId, SessEvMk.UserMsg(UserText), CancellationToken.None);
		await Env.Store.Append(SessId, SessEvMk.AssistantMsg(ReplyText, null, "fake-model"), CancellationToken.None);
		await Env.Store.Append(SessId, SessEvMk.TurnEnd("end_turn"), CancellationToken.None);
	}

	public partial async Task<nil> Title_FirstTurn_GeneratesAndSaves(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gen = MkGen(Env);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		await AppendOneTurn(Env, Meta.Id, "談談數據庫遷移", "先建影子表再切流量。");
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("數據庫遷移方案"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Title = await Gen.GenTitle(Meta.Id, CancellationToken.None);

		T(Title == "數據庫遷移方案", $"應生成整理後的標題，實際 {Title}");
		var After = await Env.Store.Get(Meta.Id, CancellationToken.None);
		T(After?.Title == "數據庫遷移方案", "標題應寫回中繼資料");
		T(Env.Llm.Reqs.Count == 1, $"應恰一次模型請求，實際 {Env.Llm.Reqs.Count}");
		T(Env.Llm.Reqs[0].Tools.Count == 0, "標題請求不應附工具");
		return NIL;
	}

	public partial async Task<nil> Title_SecondTurn_Skips(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gen = MkGen(Env);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		await AppendOneTurn(Env, Meta.Id, "第一輪", "回一");
		await AppendOneTurn(Env, Meta.Id, "第二輪", "回二");

		var Title = await Gen.GenTitle(Meta.Id, CancellationToken.None);

		T(Title is null, "二輪之後不該生成標題");
		T(Env.Llm.Reqs.Count == 0, "不該打模型（早停: 數到第二個 TurnEnd 即返回）");
		return NIL;
	}

	public partial async Task<nil> Title_EmptyOutput_KeepsEmpty(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gen = MkGen(Env);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		await AppendOneTurn(Env, Meta.Id, "只有圖片的輪次也可能有文字", "  ");
		// 模型只給空白與 Done: 整理後爲空 → 生成失敗。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("   "),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Title = await Gen.GenTitle(Meta.Id, CancellationToken.None);

		T(Title is null, "空輸出應回 null");
		var After = await Env.Store.Get(Meta.Id, CancellationToken.None);
		T(str.IsNullOrWhiteSpace(After?.Title), "標題應保持爲空");
		return NIL;
	}

	public partial async Task<nil> Title_ModelError_ReturnsNull(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gen = MkGen(Env);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		await AppendOneTurn(Env, Meta.Id, "會出錯的輪", "回");
		var ErrChunk = new Pryts.Core.Llm.LlmChunk {
			Kind = ELlmChunk.Error,
			ErrMsg = "provider exploded",
		};
		Env.Llm.Scripts.Enqueue([ErrChunk]);

		// 模型報錯走「放棄生成」而不是拋: GenTitle 的契約是失敗回 null。
		var Title = await Gen.GenTitle(Meta.Id, CancellationToken.None);
		T(Title is null, "模型報錯應回 null");
		return NIL;
	}

	public partial async Task<nil> Title_HasTitle_NoModelCall(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gen = MkGen(Env);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		await AppendOneTurn(Env, Meta.Id, "已有標題", "回");
		Meta.Title = "既有的標題";
		await Env.Store.UpdateMeta(Meta, CancellationToken.None);

		var Title = await Gen.GenTitle(Meta.Id, CancellationToken.None);

		T(Title is null, "已有標題應直接跳過");
		T(Env.Llm.Reqs.Count == 0, "不該打模型");
		return NIL;
	}

	public partial async Task<nil> Title_UsesSessionModel(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Gen = MkGen(Env);
		// 會話選專用模型, 全域是另一個: 標題應用會話的（審查需-7）。
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "session-model-x", CancellationToken.None);
		Env.Cfg._Cur.Model = "global-model-y";
		await AppendOneTurn(Env, Meta.Id, "談模型選型", "按成本與延遲選。");
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("模型選型"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		await Gen.GenTitle(Meta.Id, CancellationToken.None);

		T(Env.Llm.Reqs.Count == 1, "應恰一次模型請求");
		T(Env.Llm.Reqs[0].Model == "session-model-x", $"應用會話級模型，實際 {Env.Llm.Reqs[0].Model}");
		return NIL;
	}
}
