using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 實現文件：只放 TestFork 分片的實現，聲明見 TestFork.cs。

public partial class TestAgentEngine {
	[Doc("標題生成器：一呼叫就拋，用來驗證失敗不影響主流程。")]
	class FailingTitleGen : ISvcTitleGen {
		public Task<str?> GenTitle(str SessId, CT Ct) {
			throw new InvalidOperationException("title gen boom");
		}
	}

	public partial void RegisterFork() {
		this.AddTestCase(nameof(Store_UpdateMeta_ChangesTitleOnly), Store_UpdateMeta_ChangesTitleOnly!);
		this.AddTestCase(nameof(Agent_Fork_CopiesPrefix), Agent_Fork_CopiesPrefix!);
		this.AddTestCase(nameof(Agent_Fork_CopiesAttachments), Agent_Fork_CopiesAttachments!);
		this.AddTestCase(nameof(Agent_Fork_UnknownEventId_Throws), Agent_Fork_UnknownEventId_Throws!);
		this.AddTestCase(nameof(Agent_TitleGen_WritesTitleAfterFirstTurn), Agent_TitleGen_WritesTitleAfterFirstTurn!);
		this.AddTestCase(nameof(Agent_TitleGen_FailureDoesNotBreakTurn), Agent_TitleGen_FailureDoesNotBreakTurn!);
	}

	public partial async Task<nil> Store_UpdateMeta_ChangesTitleOnly(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("一則訊息"), CT.None);

		var Before = await Env.Store.Get(Meta.Id, CT.None);
		T(Before is not null, "應先有中繼資料");
		var EvCount = (await EngineTestKit.ReadAll(Env.Store, Meta.Id)).Count;

		// 1: 只改標題。
		Before!.Title = "新標題";
		await Env.Store.UpdateMeta(Before, CT.None);

		var After = await Env.Store.Get(Meta.Id, CT.None);
		T(After!.Title == "新標題", $"標題應更新，實際 '{After.Title}'");
		// 2: 活動時刻不動：改標題不是會話活動，不該跳到列表最前。
		T(After.UpdatedAt == Before.UpdatedAt, "UpdatedAt 不該被 UpdateMeta 改動");
		// 3: 不追加事件。
		T(
			(await EngineTestKit.ReadAll(Env.Store, Meta.Id)).Count == EvCount,
			"UpdateMeta 不該追加事件"
		);
		return NIL;
	}

	public partial async Task<nil> Agent_Fork_CopiesPrefix(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Src = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		var UserEv = SessEvMk.UserMsg("來源的問題");
		var AsstEv = SessEvMk.AssistantMsg("來源的回答", null, "fake-model");
		await Env.Store.Append(Src.Id, UserEv, CT.None);
		await Env.Store.Append(Src.Id, AsstEv, CT.None);
		// 截止點之後的事件不該被複製。
		await Env.Store.Append(Src.Id, SessEvMk.TurnEnd(SvcStopReason.EndTurn), CT.None);

		var New = await Env.Agent.Fork(Src.Id, AsstEv.Id, CT.None);

		// 1: 新會話的中繼資料。
		T(New.Id != Src.Id, "新會話應有自己的 id");
		T(New.ParentId == Src.Id, $"ParentId 應指向來源，實際 '{New.ParentId}'");
		T(New.Cwd == Src.Cwd, "工作目錄應沿用來源");

		// 2: 事件前綴複製到截止事件為止，且 id 與時間戳原樣保留。
		var NewEvs = await EngineTestKit.ReadAll(Env.Store, New.Id);
		T(
			EngineTestKit.TypeSeq(NewEvs) == "SessMeta,UserMsg,AssistantMsg",
			$"新會話事件序列不對：{EngineTestKit.TypeSeq(NewEvs)}"
		);
		T(NewEvs[1].Id == UserEv.Id, "用戶訊息的事件 id 應原樣保留");
		T(NewEvs[2].Id == AsstEv.Id, "助手訊息的事件 id 應原樣保留");
		T(NewEvs[1].Ts == UserEv.Ts, "時間戳應原樣保留");

		// 3: 來源會話不受影響。
		var SrcEvs = await EngineTestKit.ReadAll(Env.Store, Src.Id);
		T(SrcEvs.Count == 4, $"來源事件數不該變，實際 {SrcEvs.Count}");
		T(EngineTestKit.TypeSeq(SrcEvs) == "SessMeta,UserMsg,AssistantMsg,TurnEnd", "來源事件序列不該變");
		return NIL;
	}

	public partial async Task<nil> Agent_Fork_CopiesAttachments(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Src = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 來源會話有一張圖片。
		var Content = Convert.ToBase64String(Encoding.UTF8.GetBytes("image-bytes"));
		var Refs = await Env.Store.AppendAttachments(
			Src.Id,
			[new ImgIn { MediaType = "image/png", Base64 = Content }],
			CT.None
		);
		var UserEv = SessEvMk.UserMsg("看圖");
		UserEv.Attachments = Refs;
		await Env.Store.Append(Src.Id, UserEv, CT.None);

		var New = await Env.Agent.Fork(Src.Id, UserEv.Id, CT.None);

		// 2: 複製出的事件引用指向新會話自己的附件，不共用來源的路徑。
		var NewEvs = await EngineTestKit.ReadAll(Env.Store, New.Id);
		var Copied = NewEvs.Single(x => x.Type == ESessEvType.UserMsg);
		T(Copied.Attachments is { Count: 1 }, "複製出的事件應帶 1 份附件引用");
		var NewRef = Copied.Attachments![0];
		T(
			NewRef.RelPath != Refs[0].RelPath,
			"新會話的附件應有自己的路徑，不能指回來源"
		);

		// 3: 新會話讀得回原圖，來源也仍可讀。
		var Back = await Env.Store.ReadAttachment(New.Id, NewRef, CT.None);
		T(Back.MediaType == "image/png", "MIME 型別應保留");
		T(Back.Base64 == Content, "複製出的附件內容應與原圖一致");
		var SrcBack = await Env.Store.ReadAttachment(Src.Id, Refs[0], CT.None);
		T(SrcBack.Base64 == Content, "來源的附件不該被搬走");
		return NIL;
	}

	public partial async Task<nil> Agent_Fork_UnknownEventId_Throws(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Src = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);
		var Before = (await Env.Store.List(CT.None)).Count;

		var Threw = false;
		try {
			await Env.Agent.Fork(Src.Id, "NO_SUCH_EVENT", CT.None);
		}
		catch (ArgumentException) {
			Threw = true;
		}
		T(Threw, "找不到事件時應拋 ArgumentException");
		// 讀完前綴才建會話，故不該留下半成品。
		T((await Env.Store.List(CT.None)).Count == Before, "失敗的分叉不該建出新會話");
		return NIL;
	}

	public partial async Task<nil> Agent_TitleGen_WritesTitleAfterFirstTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 這一條用例要真的走生成器，故把默認關掉的裝回來。
		Env.Agent.TitleGen = new SvcTitleGen(Env.Store, Env.Llm, Env.Cfg);
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		// 1: 主回覆一段、標題請求一段。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("我來幫你看測試。"),
			EngineTestKit.ChunkDone("stop"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("「修復測試失敗」"),
			EngineTestKit.ChunkDone("stop"),
		]);

		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "幫我修測試" },
			null,
			CT.None
		);
		T(Stop == SvcStopReason.EndTurn, $"應為 end_turn，實際 {Stop}");

		// 2: 標題是背景工作；等它跑完再斷言。
		T(Env.Agent.LastTitleTask is not null, "首輪結束後應啟動標題生成");
		await Env.Agent.LastTitleTask!;

		// 3: 標題寫回中繼資料，且是整理過的一句話。
		var Got = await Env.Store.Get(Meta.Id, CT.None);
		T(Got!.Title == "修復測試失敗", $"標題應去掉引號，實際 '{Got.Title}'");

		// 4: 標題請求是一次不帶工具的短請求。
		T(Env.Llm.Reqs.Count == 2, $"應有 2 次模型請求（回覆＋標題），實際 {Env.Llm.Reqs.Count}");
		T(Env.Llm.Reqs[1].Tools.Count == 0, "標題請求不該帶工具");
		T(
			(Env.Llm.Reqs[1].Msgs[0].Text ?? "").Contains("命名器", StringComparison.Ordinal),
			"標題請求應用自己的系統提示"
		);

		// 5: 第二輪有標題了，不再生成。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("好。"),
			EngineTestKit.ChunkDone("stop"),
		]);
		var Stop2 = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "再一輪" },
			null,
			CT.None
		);
		T(Stop2 == SvcStopReason.EndTurn, "第二輪也應正常結束");
		// 第二輪也會啟動一次標題工作，但生成器看到標題已存在會立刻返回；
		// 關鍵是它不再打模型。
		if (Env.Agent.LastTitleTask is not null) {
			await Env.Agent.LastTitleTask!;
		}
		T(Env.Llm.Reqs.Count == 3, $"第二輪不該再發標題請求，實際請求數 {Env.Llm.Reqs.Count}");
		T((await Env.Store.Get(Meta.Id, CT.None))!.Title == "修復測試失敗", "標題不該被覆蓋");
		return NIL;
	}

	public partial async Task<nil> Agent_TitleGen_FailureDoesNotBreakTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Agent.TitleGen = new FailingTitleGen();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);

		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("回覆"),
			EngineTestKit.ChunkDone("stop"),
		]);
		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "你好" },
			null,
			CT.None
		);

		// 1: 主流程完全不受影響；背景工作失敗被吞掉。
		T(Stop == SvcStopReason.EndTurn, $"標題失敗不該改變停止原因，實際 {Stop}");
		if (Env.Agent.LastTitleTask is not null) {
			await Env.Agent.LastTitleTask!;
		}
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs.Last().Type == ESessEvType.TurnEnd, "TurnEnd 仍應正常落盤");
		// 2: 標題保持空，交給下一輪或人工處理。
		T(str.IsNullOrWhiteSpace((await Env.Store.Get(Meta.Id, CT.None))!.Title), "標題應保持空");
		return NIL;
	}
}
