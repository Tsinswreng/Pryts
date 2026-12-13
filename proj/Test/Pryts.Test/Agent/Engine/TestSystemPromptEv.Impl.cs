//Impl: 聲明見 TestSystemPromptEv.cs。
namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsTreeTest;

public partial class TestAgentEngine {
	public partial void RegisterSystemPromptEv(){
		this.AddTestCase(nameof(SysPrompt_RecordedOnFirstTurn), SysPrompt_RecordedOnFirstTurn!);
		this.AddTestCase(nameof(SysPrompt_NotDuplicatedOnSecondTurn), SysPrompt_NotDuplicatedOnSecondTurn!);
		this.AddTestCase(nameof(SysPrompt_RecordedWhenChanged), SysPrompt_RecordedWhenChanged!);
		this.AddTestCase(nameof(SysPrompt_NotProjectedIntoHistory), SysPrompt_NotProjectedIntoHistory!);
	}

	public partial async Task<nil> SysPrompt_RecordedOnFirstTurn(obj? O){
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);
		await RunOneTurn(Env, Meta.Id, "嗨");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var SysEvs = Evs.Where(x => x.Type == ESessEvType.SystemPrompt).ToList();

		T(SysEvs.Count == 1, $"首輪應寫一條 SystemPrompt，實際 {SysEvs.Count}");
		T(Env.Llm.Reqs.Count == 1, $"應只有一次模型請求，實際 {Env.Llm.Reqs.Count}");
		T(
			str.Equals(SysEvs[0].Text, Env.Llm.Reqs[0].Msgs[0].Text, StringComparison.Ordinal),
			"SystemPrompt 內容應等於實際送出的系統提示"
		);
		T(SysEvs[0].Text!.Contains("【基礎指令】", StringComparison.Ordinal), "內容應是系統提示全文");
		// 位置: 在 UserMsg 之後(第一步組請求時才寫)。
		var IndexOf = (ESessEvType Kind) => {
			for (var i = 0; i < Evs.Count; i++) {
				if (Evs[i].Type == Kind) {
					return i;
				}
			}
			return -1;
		};
		T(
			IndexOf(ESessEvType.SystemPrompt) > IndexOf(ESessEvType.UserMsg),
			"SystemPrompt 應排在 UserMsg 之後"
		);
		return NIL;
	}

	public partial async Task<nil> SysPrompt_NotDuplicatedOnSecondTurn(obj? O){
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);
		await RunOneTurn(Env, Meta.Id, "第一輪");
		await RunOneTurn(Env, Meta.Id, "第二輪");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var Count = Evs.Count(x => x.Type == ESessEvType.SystemPrompt);

		T(Count == 1, $"內容沒變的第二輪不該再寫，實際 {Count} 條");
		return NIL;
	}

	public partial async Task<nil> SysPrompt_RecordedWhenChanged(obj? O){
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);
		await RunOneTurn(Env, Meta.Id, "第一輪");

		// 1: 改說明檔。快取會讓變更最多延後 TTL；測試直接清掉，模擬「真的變了」。
		await File.WriteAllTextAsync(
			Path.Combine(Env.Cwd, "AGENTS.md"), "DOC-CHANGED-MARKER", CT.None
		);
		Env.PromptBuilder.ClearCache();
		await RunOneTurn(Env, Meta.Id, "第二輪");

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var SysEvs = Evs.Where(x => x.Type == ESessEvType.SystemPrompt).ToList();

		T(SysEvs.Count == 2, $"提示變更後應再寫一條，實際 {SysEvs.Count} 條");
		T(
			SysEvs[1].Text!.Contains("DOC-CHANGED-MARKER", StringComparison.Ordinal),
			"第二條應反映變更後的說明檔"
		);
		return NIL;
	}

	public partial async Task<nil> SysPrompt_NotProjectedIntoHistory(obj? O){
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Agent.CreateSess(Env.Cwd, "fake-model", CT.None);
		await RunOneTurn(Env, Meta.Id, "嗨");

		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);

		T(Hist.All(x => x.Role != EMsgRole.System), "歷史不該含 System 角色訊息");
		T(
			!Hist.Any(x => (x.Text ?? "").Contains("【基礎指令】", StringComparison.Ordinal)),
			"系統提示全文不該出現在歷史訊息裡"
		);
		return NIL;
	}

	private static partial async Task<str> RunOneTurn(EngineEnv Env, str SessId, str Text){
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("收到"),
			EngineTestKit.ChunkDone("stop"),
		]);
		await Env.Agent.Prompt(new PromptReq { SessId = SessId, Text = Text }, Env.Sink, CT.None);
		return SessId;
	}
}
