//Impl: 聲明見 TestRetry.cs。
namespace Pryts.Test.Agent.Llm;

using System.Text;
using Pryts.Client.Net.Agent;
using Pryts.Core.Llm;
using Tsinswreng.CsTreeTest;

public partial class TestLlmOpenAi{
	public partial void RegisterRetry(){
		this.AddTestCase(nameof(Retry_ThenSuccess_SingleText), Retry_ThenSuccess_SingleText!);
		this.AddTestCase(nameof(Retry_Exhausted_ReturnsError), Retry_Exhausted_ReturnsError!);
		this.AddTestCase(nameof(Retry_AfterDelta_NoDuplicateText), Retry_AfterDelta_NoDuplicateText!);
	}

	public partial async Task<nil> Retry_ThenSuccess_SingleText(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Status = 429,
			Body = """{"error":{"message":"rate limited","type":"rate_limit_error"}}""",
		});
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"content":"hi"}}]}"""
				,"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler, new OptLlmOpenAi{
			MaxRetries = 3,
			RetryBaseDelay = TimeSpan.FromMilliseconds(1),
			RetryMaxDelay = TimeSpan.FromMilliseconds(2),
		});

		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("retry"), default), default);

		T(LlmTestKit.JoinText(Chunks, ELlmChunk.Text) == "hi", "重試後應只有一段 hi, 不得重複");
		T(LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) is null, "重試成功後不該回 Error");
		T(LlmTestKit.FirstOf(Chunks, ELlmChunk.Done) is not null, "重試成功後應有 Done");
		T(Handler.ReqBodies.Count == 2, $"應恰好重試一次，實際請求 {Handler.ReqBodies.Count} 次");
		return NIL;
	}

	public partial async Task<nil> Retry_Exhausted_ReturnsError(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		// 首次 + 3 次重試 = 4 次; 全部失敗。
		for(var I = 0; I < 4; I++){
			Handler.Resps.Enqueue(new FakeHttpResp{ Status = 500, Body = "boom" });
		}
		var Svc = LlmTestKit.MkSvc(Handler, new OptLlmOpenAi{
			MaxRetries = 3,
			RetryBaseDelay = TimeSpan.FromMilliseconds(1),
			RetryMaxDelay = TimeSpan.FromMilliseconds(2),
		});

		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("exhaust"), default), default);

		var Err = LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) ?? throw new Exception("缺少 Error 片段");
		T(Err.Retryable == true, "最後回報的仍是可重試的錯誤");
		T(Handler.ReqBodies.Count == 4, $"應重試 3 次，實際請求 {Handler.ReqBodies.Count} 次");
		return NIL;
	}

	public partial async Task<nil> Retry_AfterDelta_NoDuplicateText(obj? O){
		var T = Assert.IsTrue;
		// 先吐一條完整事件, 再斷線; 腳本只有這一條響應, 一旦重試就會撞上「沒有響應」而失敗。
		var First = "data: " + """{"choices":[{"index":0,"delta":{"content":"重複"}}]}""" + "\n\n";
		var FirstBytes = Encoding.UTF8.GetBytes(First);
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentStream = new FakeStream{
				Data = [.. FirstBytes, .. Encoding.UTF8.GetBytes("{\"choices\":")],
				ThrowAt = FirstBytes.Length,
			},
		});
		var Svc = LlmTestKit.MkSvc(Handler, new OptLlmOpenAi{
			MaxRetries = 3,
			RetryBaseDelay = TimeSpan.FromMilliseconds(1),
			RetryMaxDelay = TimeSpan.FromMilliseconds(2),
		});

		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("no dup"), default), default);

		T(LlmTestKit.JoinText(Chunks, ELlmChunk.Text) == "重複", "已吐出的文字不得因重試再出現一次");
		T(LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) is not null, "斷線後應以 Error 結束");
		T(Handler.ReqBodies.Count == 1, $"吐過增量後不得重試，實際請求 {Handler.ReqBodies.Count} 次");
		return NIL;
	}
}
