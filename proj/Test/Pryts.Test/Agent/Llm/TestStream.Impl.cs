//Impl: 聲明見 TestStream.cs。
namespace Pryts.Test.Agent.Llm;

using Pryts.Core.Llm;
using Tsinswreng.CsTreeTest;

public partial class TestLlmOpenAi{
	public partial void RegisterStream(){
		this.AddTestCase(nameof(Text_ChunksInOrder), Text_ChunksInOrder!);
		this.AddTestCase(nameof(Thinking_MappedSeparately), Thinking_MappedSeparately!);
		this.AddTestCase(nameof(ToolCall_SingleAccumulates), ToolCall_SingleAccumulates!);
		this.AddTestCase(nameof(ToolCalls_ParallelAccumulate), ToolCalls_ParallelAccumulate!);
		this.AddTestCase(nameof(Usage_ReportedBeforeDone), Usage_ReportedBeforeDone!);
		this.AddTestCase(nameof(Done_WithoutFinishReason), Done_WithoutFinishReason!);
		this.AddTestCase(nameof(Usage_CacheHit_DeepSeekStyle), Usage_CacheHit_DeepSeekStyle!);
		this.AddTestCase(nameof(Usage_CacheHit_OpenAiStyleDetails), Usage_CacheHit_OpenAiStyleDetails!);
	}

	public partial async Task<nil> Text_ChunksInOrder(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"content":"你"}}]}"""
				,"""{"choices":[{"index":0,"delta":{"content":"好"}}]}"""
				// 空串是供應商常見的「這一步沒有內容」, 不能變成一條片段。
				,"""{"choices":[{"index":0,"delta":{"content":""}}]}"""
				,"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(
			Svc.Stream(MkUserReq("hi"), default), default
		);

		T(LlmTestKit.JoinText(Chunks, ELlmChunk.Text) == "你好", "文字增量應按到達順序拼接");
		T(LlmTestKit.FirstOf(Chunks, ELlmChunk.Thinking) is null, "不該憑空產生思考片段");
		var Done = LlmTestKit.FirstOf(Chunks, ELlmChunk.Done) ?? throw new Exception("缺少 Done 片段");
		T(Done.StopReason == "stop", $"停止原因應原樣帶回，實際 {Done.StopReason}");
		T(Chunks[^1].Kind == ELlmChunk.Done, "Done 必須是最後一條片段");
		return NIL;
	}

	public partial async Task<nil> Thinking_MappedSeparately(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"reasoning_content":"先想"}}]}"""
				,"""{"choices":[{"index":0,"delta":{"reasoning_content":"一下"}}]}"""
				,"""{"choices":[{"index":0,"delta":{"content":"答案"}}]}"""
				,"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(
			Svc.Stream(MkUserReq("q"), default), default
		);

		T(LlmTestKit.JoinText(Chunks, ELlmChunk.Thinking) == "先想一下", "思考增量應拼接成 Thinking");
		T(LlmTestKit.JoinText(Chunks, ELlmChunk.Text) == "答案", "正文不應混進思考");
		return NIL;
	}

	public partial async Task<nil> ToolCall_SingleAccumulates(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":0,"id":"call_1","type":"function","function":{"name":"get_weather","arguments":""}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":0,"function":{"arguments":"{\"city\":"}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":0,"function":{"arguments":"\"上海\"}"}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{},"finish_reason":"tool_calls"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(
			Svc.Stream(MkUserReq("weather?"), default), default
		);

		var Calls = LlmTestKit.AccumulateToolCalls(Chunks);
		T(Calls.Count == 1, $"應只有一次工具調用，實際 {Calls.Count}");
		T(Calls[0].Id == "call_1", $"調用標識應只在首片出現一次，實際 {Calls[0].Id}");
		T(Calls[0].Name == "get_weather", $"工具名應為 get_weather，實際 {Calls[0].Name}");
		T(Calls[0].ArgsJson == """{"city":"上海"}""", $"參數分片應累積成完整 JSON，實際 {Calls[0].ArgsJson}");
		var Done = LlmTestKit.FirstOf(Chunks, ELlmChunk.Done) ?? throw new Exception("缺少 Done 片段");
		T(Done.StopReason == "tool_calls", $"停止原因應為 tool_calls，實際 {Done.StopReason}");
		return NIL;
	}

	public partial async Task<nil> ToolCalls_ParallelAccumulate(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			// 兩個調用的分片交錯到達: 累積必須按 index 分開, 不能按到達順序一股腦串。
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":0,"id":"call_a","type":"function","function":{"name":"read","arguments":"{\"p\":"}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":1,"id":"call_b","type":"function","function":{"name":"glob","arguments":"{\"q\":"}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":0,"function":{"arguments":"\"a\"}"}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{"tool_calls":[{"index":1,"function":{"arguments":"\"b\"}"}}]}}]}"""
				,"""{"choices":[{"index":0,"delta":{},"finish_reason":"tool_calls"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(
			Svc.Stream(MkUserReq("two tools"), default), default
		);

		var Calls = LlmTestKit.AccumulateToolCalls(Chunks);
		T(Calls.Count == 2, $"應有兩次工具調用，實際 {Calls.Count}");
		T(Calls[0].Index == 0 && Calls[0].Name == "read", "第一次調用應為 read");
		T(Calls[0].ArgsJson == """{"p":"a"}""", $"第一次調用參數錯：{Calls[0].ArgsJson}");
		T(Calls[1].Index == 1 && Calls[1].Name == "glob", "第二次調用應為 glob");
		T(Calls[1].ArgsJson == """{"q":"b"}""", $"第二次調用參數錯：{Calls[1].ArgsJson}");
		return NIL;
	}

	public partial async Task<nil> Usage_ReportedBeforeDone(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			// 真實順序: 增量 → finish_reason → 用量 → [DONE]。
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"content":"x"}}]}"""
				,"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
				,"""{"choices":[],"usage":{"prompt_tokens":100,"completion_tokens":50,"prompt_cache_hit_tokens":30}}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(
			Svc.Stream(MkUserReq("usage"), default), default
		);

		var Usage = LlmTestKit.FirstOf(Chunks, ELlmChunk.Usage) ?? throw new Exception("缺少 Usage 片段");
		T(Usage.InTokens == 100, $"輸入 token 應為 100，實際 {Usage.InTokens}");
		T(Usage.OutTokens == 50, $"輸出 token 應為 50，實際 {Usage.OutTokens}");
		T(Usage.CacheHitTokens == 30, $"快取命中應為 30，實際 {Usage.CacheHitTokens}");
		T(Chunks[^1].Kind == ELlmChunk.Done, "Done 必須在用量之後");
		return NIL;
	}

	public partial async Task<nil> Done_WithoutFinishReason(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{"content":"x"}}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(
			Svc.Stream(MkUserReq("no finish"), default), default
		);

		var Done = LlmTestKit.FirstOf(Chunks, ELlmChunk.Done) ?? throw new Exception("缺少 Done 片段");
		// 沒收到 finish_reason 就留 null, 由引擎決定映射成甚麼; 本層不編造。
		T(Done.StopReason is null, $"沒收到 finish_reason 時 StopReason 應為 null，實際 {Done.StopReason}");
		T(Chunks[^1].Kind == ELlmChunk.Done, "Done 必須是最後一條片段");
		return NIL;
	}

	public partial async Task<nil> Usage_CacheHit_DeepSeekStyle(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[],"usage":{"prompt_tokens":10,"completion_tokens":5,"prompt_cache_hit_tokens":7}}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("cache"), default), default);

		var Usage = LlmTestKit.FirstOf(Chunks, ELlmChunk.Usage) ?? throw new Exception("缺少 Usage 片段");
		T(Usage.CacheHitTokens == 7, $"快取命中應為 7，實際 {Usage.CacheHitTokens}");
		return NIL;
	}

	public partial async Task<nil> Usage_CacheHit_OpenAiStyleDetails(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			// 網關(nextco 等)用的是 OpenAI 的巢狀形狀; 這條路徑以前會讓命中數永遠是 null。
			Body = LlmTestKit.MkSse(
				"""{"choices":[],"usage":{"prompt_tokens":10,"completion_tokens":5,"prompt_tokens_details":{"cached_tokens":6}}}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Chunks = await LlmTestKit.Collect(Svc.Stream(MkUserReq("cache2"), default), default);

		var Usage = LlmTestKit.FirstOf(Chunks, ELlmChunk.Usage) ?? throw new Exception("缺少 Usage 片段");
		T(Usage.CacheHitTokens == 6, $"巢狀快取命中應為 6，實際 {Usage.CacheHitTokens}");
		return NIL;
	}

	private static partial LlmReq MkUserReq(str Text){
		return new LlmReq{
			Msgs = [new LlmMsg{ Role = EMsgRole.User, Text = Text }],
		};
	}
}
