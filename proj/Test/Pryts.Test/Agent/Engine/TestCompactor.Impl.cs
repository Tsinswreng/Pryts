using Pryts.Biz.Agent.Compact;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 實現文件：只放 TestCompactor 分片的實現，聲明見 TestCompactor.cs。

public partial class TestAgentEngine {
	public partial void RegisterCompactor() {
		this.AddTestCase(nameof(Compact_BelowThreshold_DoesNothing), Compact_BelowThreshold_DoesNothing!);
		this.AddTestCase(nameof(Compact_AboveThreshold_ReplacesHistory), Compact_AboveThreshold_ReplacesHistory!);
		this.AddTestCase(nameof(Compact_EmptySummary_Skipped), Compact_EmptySummary_Skipped!);
		this.AddTestCase(nameof(Compact_UsesConfiguredPrompt), Compact_UsesConfiguredPrompt!);
		this.AddTestCase(nameof(Compact_ClipKeepsPriorSummaryAndTail), Compact_ClipKeepsPriorSummaryAndTail!);
		this.AddTestCase(nameof(Compact_SlimsToolContent), Compact_SlimsToolContent!);
		this.AddTestCase(nameof(Compact_SlimDoesNotMutateInput), Compact_SlimDoesNotMutateInput!);
	}

	public partial async Task<nil> Compact_BelowThreshold_DoesNothing(obj? O) {
		var T = Assert.IsTrue;
		// 閾值故意開很大：任何正常長度的歷史都不該觸發。
		using var Env = EngineTestKit.MkEnv(CompactThreshold: 100000);
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("很短的一句"), CT.None);

		T(await Env.Compactor.MaybeCompact(Meta.Id, CT.None) == false, "未超過閾值不該壓縮");
		// 壓縮器不該為了判斷而呼叫模型。
		T(Env.Llm.Reqs.Count == 0, $"未壓縮時不該請求模型，實際 {Env.Llm.Reqs.Count} 次");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(!Evs.Any(x => x.Type == ESessEvType.Compact), "不該追加 Compact 事件");
		return NIL;
	}

	public partial async Task<nil> Compact_AboveThreshold_ReplacesHistory(obj? O) {
		var T = Assert.IsTrue;
		// 閾值故意開很小：一段長訊息就足以超過。
		using var Env = EngineTestKit.MkEnv(CompactThreshold: 10);
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var Long = new str('長', 400);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg(Long), CT.None);
		// 至少要有一問一答才有「可摘要的歷史」；只有一條訊息時 ForceCompact 會判定歷史太短。
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("我明白了。", null, "m"), CT.None);

		// 1: 摘要由模型生成；腳本只吐正文與正常結束。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("摘要內容：用戶要求一件很長的事。"),
			EngineTestKit.ChunkDone("stop"),
		]);

		T(await Env.Compactor.MaybeCompact(Meta.Id, CT.None) == true, "超過閾值應執行壓縮");

		// 2: 摘要請求本身是一次模型呼叫，且不帶工具。
		T(Env.Llm.Reqs.Count == 1, $"應呼叫模型 1 次生成摘要，實際 {Env.Llm.Reqs.Count}");
		T(Env.Llm.Reqs[0].Tools.Count == 0, "摘要請求不該帶工具");

		// 3: 日誌尾部應是 Compact 事件，正文即摘要。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var Last = Evs.Last();
		T(Last.Type == ESessEvType.Compact, $"最後一條應是 Compact，實際 {Last.Type}");
		T(
			(Last.Text ?? "").Contains("摘要內容", StringComparison.Ordinal),
			"Compact 事件應帶摘要正文"
		);

		// 4: 壓縮後的歷史由摘要起頭，且不再含被壓掉的長文。
		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 1, $"壓縮後應只剩摘要這 1 條，實際 {Hist.Count}");
		T(Hist[0].Text!.Contains("摘要內容", StringComparison.Ordinal), "歷史應由摘要構成");
		T(Hist[0].Text!.Contains("已壓縮", StringComparison.Ordinal), "摘要應標明歷史被壓縮過");
		T(!Hist[0].Text!.Contains(Long, StringComparison.Ordinal), "被壓掉的原文不該還在歷史裡");

		// 5: 再問一次：摘要很短，已低於閾值，不該重複壓縮。
		T(await Env.Compactor.MaybeCompact(Meta.Id, CT.None) == false, "壓縮後應回到閾值以下");
		return NIL;
	}

	public partial async Task<nil> Compact_EmptySummary_Skipped(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv(CompactThreshold: 10);
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg(new str('字', 400)), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("收到。", null, "m"), CT.None);

		// 模型只回結束、沒有正文：這種摘要不能採用。
		Env.Llm.Scripts.Enqueue([EngineTestKit.ChunkDone("stop")]);

		T(await Env.Compactor.MaybeCompact(Meta.Id, CT.None) == false, "空摘要應視為未壓縮");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(!Evs.Any(x => x.Type == ESessEvType.Compact), "空摘要不該追加 Compact 事件");
		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 2, "歷史應保持原樣（一問一答）");
		return NIL;
	}
}


public partial class TestAgentEngine {
	public partial async Task<nil> Compact_UsesConfiguredPrompt(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Cfg._Cur.CompactPrompt = "自訂摘要提示：只保留檔案與待辦。";
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("做了很多事情"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("好的。", null, "m"), CT.None);

		// 1: 摘要器回一段正文，讓 ForceCompact 真的走到追加事件。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("摘要：做了很多事情。"),
			EngineTestKit.ChunkDone("stop"),
		]);
		T(await Env.Compactor.ForceCompact(Meta.Id, CT.None), "ForceCompact 應成功");

		// 2: 送進模型的系統提示就是配置的那一段。
		T(Env.Llm.Reqs.Count == 1, $"應有一次摘要請求，實際 {Env.Llm.Reqs.Count}");
		var SysMsg = Env.Llm.Reqs[0].Msgs[0];
		T(SysMsg.Role == EMsgRole.System, "第一條應是系統提示");
		T(
			SysMsg.Text == "自訂摘要提示：只保留檔案與待辦。",
			$"應使用配置的提示詞，實際 '{SysMsg.Text}'"
		);
		return NIL;
	}
	public partial async Task<nil> Compact_ClipKeepsPriorSummaryAndTail(obj? O) {
		var T = Assert.IsTrue;
		// 閾值很小讓它一定觸發；真正的重點是輸入遠超過 16000 字的截斷預算。
		using var Env = EngineTestKit.MkEnv(CompactThreshold: 10);
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		// 先前摘要放在最前面：它是更早歷史的唯一記錄，截斷時必須保住。
		await Env.Store.Append(Meta.Id, SessEvMk.CompactEv("PRIOR-SUMMARY-MARKER"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("HEAD-MARKER"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("開頭回覆。", null, "m"), CT.None);

		// 中段塞一個標記，再鋪大量內容把總長推到截斷線以上。
		for (var i = 0; i < 20; i++) {
			var Body = new str('甲', 1200);
			if (i == 9) {
				Body = "MID-MARKER " + Body;
			}
			await Env.Store.Append(Meta.Id, SessEvMk.UserMsg(Body), CT.None);
			await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("收到。", null, "m"), CT.None);
		}
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("TAIL-MARKER"), CT.None);

		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("摘要"),
			EngineTestKit.ChunkDone("stop"),
		]);
		T(await Env.Compactor.MaybeCompact(Meta.Id, CT.None) == true, "超過閾值應壓縮");

		T(Env.Llm.Reqs.Count == 1, $"應只有一次摘要請求，實際 {Env.Llm.Reqs.Count}");
		var Transcript = Env.Llm.Reqs[0].Msgs[1].Text ?? "";
		T(Transcript.Contains("PRIOR-SUMMARY-MARKER", StringComparison.Ordinal), "開頭的先前摘要必須保留");
		T(Transcript.Contains("TAIL-MARKER", StringComparison.Ordinal), "結尾必須保留");
		T(Transcript.Contains("（中段因長度限制省略）", StringComparison.Ordinal), "應標明中段被截斷");
		T(!Transcript.Contains("MID-MARKER", StringComparison.Ordinal), "中段標記應被截掉（取捨）");
		return NIL;
	}

	public partial async Task<nil> Compact_SlimsToolContent(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv(CompactThreshold: 10);
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("讀一個很大的檔。"), CT.None);
		var Call = new ToolCall { Id = "c1", Name = "read", ArgsJson = "{}" };
		await Env.Store.Append(
			Meta.Id
			,SessEvMk.AssistantMsg("", null, "m")
			,CT.None
		);
		await Env.Store.Append(Meta.Id, SessEvMk.ToolCallEv(Call), CT.None);
		// 工具結果中間放一個標記，頭尾各放一個；壓縮後應只剩頭尾。
		var Big = "TOOL-HEAD-MARKER " + new str('乙', 3000) + " TOOL-MID-MARKER " + new str('乙', 3000) + " TOOL-TAIL-MARKER";
		await Env.Store.Append(
			Meta.Id
			,SessEvMk.ToolResultEv(Call, new ToolOut { Content = Big })
			,CT.None
		);

		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("摘要"),
			EngineTestKit.ChunkDone("stop"),
		]);
		T(await Env.Compactor.MaybeCompact(Meta.Id, CT.None) == true, "超過閾值應壓縮");

		var Transcript = Env.Llm.Reqs[0].Msgs[1].Text ?? "";
		T(Transcript.Contains("TOOL-HEAD-MARKER", StringComparison.Ordinal), "工具結果開頭應保留");
		T(Transcript.Contains("TOOL-TAIL-MARKER", StringComparison.Ordinal), "工具結果結尾應保留");
		T(Transcript.Contains("（工具輸出中段省略）", StringComparison.Ordinal), "應標明工具輸出被壓縮");
		T(!Transcript.Contains("TOOL-MID-MARKER", StringComparison.Ordinal), "工具結果中段應被砍掉");
		return NIL;
	}

	public partial async Task<nil> Compact_SlimDoesNotMutateInput(obj? O) {
		var T = Assert.IsTrue;
		// 1: 造一條遠超壓縮上限的工具結果，並記下原值。
		var Long = new str('工', 5000);
		var Msgs = new List<LlmMsg> {
			new() {
				Role = EMsgRole.Tool,
				ToolCallId = "call_1",
				ToolName = "read",
				ToolContent = Long,
			},
			new() {
				Role = EMsgRole.User,
				Text = "你看完了嗎",
			},
		};
		var BeforeTool = Msgs[0].ToolContent;
		var BeforeUser = Msgs[1].Text;

		// 2: 壓縮回一份新清單。
		var Slim = SvcCompactor.SlimForSummary(Msgs);

		// 3: 原清單一個字都不能被改，回傳的物件也不能是同一批實例。
		T(Msgs.Count == 2, $"原清單長度不該變，實際 {Msgs.Count}");
		T(ReferenceEquals(Msgs[0], Slim[0]) == false, "回傳的訊息必須是複本，不能是原物件");
		T(str.Equals(Msgs[0].ToolContent, BeforeTool), "原工具結果被就地改寫了");
		T(str.Equals(Msgs[1].Text, BeforeUser), "原訊息文字被就地改寫了");
		T(Slim[0].ToolContent!.Length < BeforeTool!.Length, "複本的工具結果應該被壓短");
		T(Slim[0].ToolCallId == "call_1" && Slim[0].ToolName == "read", "複本要保留調用標識與工具名");
		await Task.CompletedTask;
		return NIL;
	}
}
