//Impl: 聲明見 TestStreamErr.cs。
namespace Pryts.Test.Agent.Llm;

using System.Text;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Net.Agent;
using Pryts.Core.Llm;
using Tsinswreng.CsCfg;
using Tsinswreng.CsTreeTest;

public partial class TestLlmOpenAi{
	public partial void RegisterErr(){
		this.AddTestCase(nameof(Http_Unauthorized_NotRetryable), Http_Unauthorized_NotRetryable!);
		this.AddTestCase(nameof(Http_TooManyRequests_Retryable), Http_TooManyRequests_Retryable!);
		this.AddTestCase(nameof(Http_ServerError_Retryable), Http_ServerError_Retryable!);
		this.AddTestCase(nameof(Stream_Interrupted_NetworkErr), Stream_Interrupted_NetworkErr!);
		this.AddTestCase(nameof(ContentFilter_Refused_NotRetryable), ContentFilter_Refused_NotRetryable!);
		this.AddTestCase(nameof(Network_Throw_Retryable), Network_Throw_Retryable!);
		this.AddTestCase(nameof(Config_MissingApiKey_NoRequest), Config_MissingApiKey_NoRequest!);
		this.AddTestCase(nameof(Cancel_ThrowsOperationCanceled), Cancel_ThrowsOperationCanceled!);
		this.AddTestCase(nameof(Timeout_ErrorRetryable), Timeout_ErrorRetryable!);
	}

	public partial async Task<nil> Http_Unauthorized_NotRetryable(obj? O){
		var T = Assert.IsTrue;
		var Err = await CollectErr(new FakeHttpResp{
			Status = 401,
			Body = """{"error":{"message":"invalid api key","type":"authentication_error"}}""",
		});

		T(Err.Retryable == false, "401 不該可重試");
		T(Err.ErrMsg?.Contains("HTTP 401") == true, $"ErrMsg 應帶狀態碼，實際 {Err.ErrMsg}");
		T(Err.ErrMsg?.Contains("invalid api key") == true, $"ErrMsg 應帶服務端訊息，實際 {Err.ErrMsg}");
		return NIL;
	}

	public partial async Task<nil> Http_TooManyRequests_Retryable(obj? O){
		var T = Assert.IsTrue;
		var Err = await CollectErr(new FakeHttpResp{
			Status = 429,
			Body = """{"error":{"message":"rate limited","type":"rate_limit_error"}}""",
		});

		T(Err.Retryable == true, "429 應可重試");
		T(Err.ErrMsg?.Contains("HTTP 429") == true, $"ErrMsg 應帶狀態碼，實際 {Err.ErrMsg}");
		return NIL;
	}

	public partial async Task<nil> Http_ServerError_Retryable(obj? O){
		var T = Assert.IsTrue;
		var Err = await CollectErr(new FakeHttpResp{
			Status = 500,
			Body = "internal server error",
		});

		T(Err.Retryable == true, "5xx 應可重試");
		T(Err.ErrMsg?.Contains("500") == true, $"ErrMsg 應帶狀態碼，實際 {Err.ErrMsg}");
		return NIL;
	}

	public partial async Task<nil> Stream_Interrupted_NetworkErr(obj? O){
		var T = Assert.IsTrue;
		// 先完整送出一條事件, 再讓下一次讀取拋錯: 模擬「已經生成到一半就斷線」。
		var First = "data: " + """{"choices":[{"index":0,"delta":{"content":"半"}}]}""" + "\n\n";
		var FirstBytes = Encoding.UTF8.GetBytes(First);
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentStream = new FakeStream{
				Data = [.. FirstBytes, .. Encoding.UTF8.GetBytes("data: {\"choices\":")],
				ThrowAt = FirstBytes.Length,
			},
		});
		// 重試開到 3 次: 若實現誤判可重試, 這個腳本會因為沒有第二條響應而立刻失敗。
		var Svc = LlmTestKit.MkSvc(Handler, new OptLlmOpenAi{
			MaxRetries = 3,
			RetryBaseDelay = TimeSpan.FromMilliseconds(1),
			RetryMaxDelay = TimeSpan.FromMilliseconds(2),
		});
		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("interrupt"), default), default);

		T(LlmTestKit.JoinText(Chunks, ELlmChunk.Text) == "半", "中斷前的內容應已吐出");
		var Err = LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) ?? throw new Exception("缺少 Error 片段");
		T(Err.Retryable == true, "連線中斷應標為可重試");
		T(Err.ErrMsg?.Contains("network") == true, $"ErrMsg 應標明 network，實際 {Err.ErrMsg}");
		T(Handler.ReqBodies.Count == 1, $"吐過增量後不得重試，實際請求 {Handler.ReqBodies.Count} 次");
		return NIL;
	}

	public partial async Task<nil> ContentFilter_Refused_NotRetryable(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{},"finish_reason":"content_filter"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("refuse"), default), default);

		var Err = LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) ?? throw new Exception("缺少 Error 片段");
		T(Err.Retryable == false, "內容拒絕不可重試");
		T(Err.ErrMsg?.Contains("content_refused") == true, $"ErrMsg 應標明 content_refused，實際 {Err.ErrMsg}");
		T(LlmTestKit.FirstOf(Chunks, ELlmChunk.Done) is null, "內容拒絕時不得再吐 Done");
		return NIL;
	}

	public partial async Task<nil> Network_Throw_Retryable(obj? O){
		var T = Assert.IsTrue;
		var Err = await CollectErr(new FakeHttpResp{
			Throw = new HttpRequestException("dns failure"),
		});

		T(Err.Retryable == true, "連線失敗應可重試");
		T(Err.ErrMsg?.Contains("network") == true, $"ErrMsg 應標明 network，實際 {Err.ErrMsg}");
		return NIL;
	}

	public partial async Task<nil> Config_MissingApiKey_NoRequest(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		var Cfg = new DictCfgReader();
		Cfg.Dict[nameof(KeysAppCfg.ApiBaseUrl)] = "http://fake.local";
		// 金鑰留空: 這是部署錯誤, 不該靠一次注定 401 的請求才發現。
		Cfg.Dict[nameof(KeysAppCfg.ApiKey)] = "";
		Cfg.Dict[nameof(KeysAppCfg.Model)] = "test-model";
		var Svc = new SvcLlmOpenAi(Cfg, Handler);

		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("no key"), default), default);

		var Err = LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) ?? throw new Exception("缺少 Error 片段");
		T(Err.Retryable == false, "配置缺失不可重試");
		T(Err.ErrMsg?.Contains("config") == true, $"ErrMsg 應標明 config，實際 {Err.ErrMsg}");
		T(Handler.ReqBodies.Count == 0, "配置缺失時不該發出請求");
		return NIL;
	}

	public partial async Task<nil> Cancel_ThrowsOperationCanceled(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			// 永遠不來資料; 只有取消能讓它結束, 正好用來驗證取消語義。
			ContentStream = new FakeStream{ Block = true },
		});
		var Svc = LlmTestKit.MkSvc(Handler, new OptLlmOpenAi{ IdleTimeout = TimeSpan.FromSeconds(30) });
		using var Cts = new CancellationTokenSource();
		Cts.CancelAfter(100);

		var Canceled = false;
		try{
			await LlmTestKit.Collect(Svc.Stream(MkUserReq("cancel"), Cts.Token), Cts.Token);
		} catch(OperationCanceledException){
			Canceled = true;
		}
		T(Canceled, "取消時應拋 OperationCanceledException");
		return NIL;
	}

	public partial async Task<nil> Timeout_ErrorRetryable(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			ContentStream = new FakeStream{ Block = true },
		});
		// 空閒超時要短: 用例不能真的等一分鐘。
		var Svc = LlmTestKit.MkSvc(Handler, new OptLlmOpenAi{
			MaxRetries = 0,
			IdleTimeout = TimeSpan.FromMilliseconds(100),
		});

		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("timeout"), default), default);

		var Err = LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) ?? throw new Exception("缺少 Error 片段");
		T(Err.Retryable == true, "超時應可重試");
		T(Err.ErrMsg?.Contains("timeout") == true, $"ErrMsg 應標明 timeout，實際 {Err.ErrMsg}");
		return NIL;
	}

	[Doc("跑一次只有一條響應的請求, 取回那條 Error 片段; 沒有 Error 時讓用例失敗。")]
	private static partial async Task<LlmChunk> CollectErr(FakeHttpResp Resp){
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(Resp);
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("err"), default), default);
		return LlmTestKit.FirstOf(Chunks, ELlmChunk.Error) ?? throw new Exception("缺少 Error 片段");
	}
}
