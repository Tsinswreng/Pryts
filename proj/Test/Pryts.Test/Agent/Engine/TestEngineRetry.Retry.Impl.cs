namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件: 只放本分片用例的實現, 聲明見 TestEngineRetry.Retry.cs。
public partial class TestEngineRetry {

	public partial void RegisterRetry() {
		this.AddTestCase(nameof(Retry_RetryableError_RetriesWholeStep), Retry_RetryableError_RetriesWholeStep!);
		this.AddTestCase(nameof(Retry_NonRetryable_NoRetry), Retry_NonRetryable_NoRetry!);
		this.AddTestCase(nameof(Retry_ExceedsLimit_Stops), Retry_ExceedsLimit_Stops!);
	}

	[Doc("造一個可重試的錯誤片段。")]
	static LlmChunk RetryableErr(str Msg) {
		return new LlmChunk { Kind = ELlmChunk.Error, ErrMsg = Msg, Retryable = true };
	}

	public partial async Task<nil> Retry_RetryableError_RetriesWholeStep(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 第一次: 半截正文後可重試地斷掉; 重試那一次: 完整正文＋正常結束。
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("partial that must be discarded"),
			RetryableErr("connection reset"),
		]);
		Env.Llm.Scripts.Enqueue([
			EngineTestKit.ChunkText("full answer"),
			EngineTestKit.ChunkDone("end_turn"),
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var Sink = new RecordingSink();
		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "hi" }, Sink, CancellationToken.None
		);

		T(Stop == SvcStopReason.EndTurn, $"重試後應正常結束，實際 {Stop}");
		T(Env.Llm.Reqs.Count == 2, $"應恰兩次模型請求（原＋重試），實際 {Env.Llm.Reqs.Count}");
		// 重試丟棄半截內容: 日誌裏只應有完整正文那條 AssistantMsg。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		var Assistant = Evs.Where(x => x.Type == ESessEvType.AssistantMsg).ToList();
		T(Assistant.Count == 1, $"應恰一條助手訊息，實際 {Assistant.Count}");
		T(Assistant[0].Text == "full answer", $"半截內容不應被提交，實際 {Assistant[0].Text}");
		// 接收端看到兩次「回覆」包裹（AssistantStart×2）——重試是新的一次回覆。
		T(
			Sink.Deltas.Count(x => x.Kind == EAgentDeltaKind.AssistantStart) == 2,
			"重試應以新的 AssistantStart 開始"
		);
		return NIL;
	}

	public partial async Task<nil> Retry_NonRetryable_NoRetry(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		Env.Llm.Scripts.Enqueue([
			new LlmChunk { Kind = ELlmChunk.Error, ErrMsg = "bad api key", Retryable = false },
		]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "hi" }, null, CancellationToken.None
		);

		T(Stop == SvcStopReason.Error, $"不可重試應走錯誤路徑，實際 {Stop}");
		T(Env.Llm.Reqs.Count == 1, $"不該重試，實際 {Env.Llm.Reqs.Count} 次請求");
		return NIL;
	}

	public partial async Task<nil> Retry_ExceedsLimit_Stops(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		// 上限 2: 原次＋兩次重試全都斷, 之後不再試。
		Env.Cfg._Cur.MaxStreamRetries = 2;
		Env.Llm.Scripts.Enqueue([RetryableErr("boom 1")]);
		Env.Llm.Scripts.Enqueue([RetryableErr("boom 2")]);
		Env.Llm.Scripts.Enqueue([RetryableErr("boom 3")]);

		var Meta = await Env.Agent.CreateSess(Env.Cwd, null, CancellationToken.None);
		var Stop = await Env.Agent.Prompt(
			new PromptReq { SessId = Meta.Id, Text = "hi" }, null, CancellationToken.None
		);

		T(Stop == SvcStopReason.Error, $"超限後應走錯誤路徑，實際 {Stop}");
		T(Env.Llm.Reqs.Count == 3, $"應恰三次請求（原＋2 重試），實際 {Env.Llm.Reqs.Count}");
		return NIL;
	}
}
