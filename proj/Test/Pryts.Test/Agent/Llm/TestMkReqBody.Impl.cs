//Impl: 聲明見 TestMkReqBody.cs。
namespace Pryts.Test.Agent.Llm;

using System.Text.Json;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

public partial class TestLlmOpenAi{
	public partial void RegisterReqBody(){
		this.AddTestCase(nameof(ReqBody_Messages), ReqBody_Messages!);
		this.AddTestCase(nameof(ReqBody_Images_DataUrl), ReqBody_Images_DataUrl!);
		this.AddTestCase(nameof(ReqBody_Tools_ParamsSchema), ReqBody_Tools_ParamsSchema!);
		this.AddTestCase(nameof(ReqBody_OptionalParams), ReqBody_OptionalParams!);
	}

	public partial async Task<nil> ReqBody_Messages(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Req = new LlmReq{
			Model = "explicit-model",
			Msgs = [
				new LlmMsg{ Role = EMsgRole.System, Text = "sys" },
				new LlmMsg{ Role = EMsgRole.User, Text = "hi" },
				new LlmMsg{
					Role = EMsgRole.Assistant,
					Text = "calling",
					ToolCalls = [new ToolCall{ Id = "call_1", Name = "read", ArgsJson = """{"p":"a"}""" }],
				},
				new LlmMsg{ Role = EMsgRole.Tool, ToolCallId = "call_1", ToolName = "read", ToolContent = "ok" },
			],
		};

		await LlmTestKit.Collect(Svc.Stream(Req, default), default);

		using var Doc = JsonDocument.Parse(Handler.ReqBodies[0]);
		var Root = Doc.RootElement;
		T(Root.GetProperty("model").GetString() == "explicit-model", "請求指定的模型應優先於配置");
		T(Root.GetProperty("stream").GetBoolean(), "必須是串流請求");
		T(Root.GetProperty("stream_options").GetProperty("include_usage").GetBoolean(), "必須要求用量結算");

		var Msgs = Root.GetProperty("messages");
		T(Msgs.GetArrayLength() == 4, $"應有四條消息，實際 {Msgs.GetArrayLength()} 條");
		T(Msgs[0].GetProperty("role").GetString() == "system", "第一條應為 system");
		T(Msgs[0].GetProperty("content").GetString() == "sys", "system 內容錯");
		T(Msgs[1].GetProperty("role").GetString() == "user", "第二條應為 user");
		T(Msgs[1].GetProperty("content").GetString() == "hi", "user 內容錯");

		var Assistant = Msgs[2];
		T(Assistant.GetProperty("role").GetString() == "assistant", "第三條應為 assistant");
		T(Assistant.GetProperty("content").GetString() == "calling", "assistant 正文錯");
		var Calls = Assistant.GetProperty("tool_calls");
		T(Calls.GetArrayLength() == 1, "assistant 應帶一次工具調用");
		T(Calls[0].GetProperty("id").GetString() == "call_1", "調用標識錯");
		T(Calls[0].GetProperty("type").GetString() == "function", "調用型別固定為 function");
		T(Calls[0].GetProperty("function").GetProperty("name").GetString() == "read", "工具名錯");
		T(Calls[0].GetProperty("function").GetProperty("arguments").GetString() == """{"p":"a"}""", "參數應原樣帶回");

		var Tool = Msgs[3];
		T(Tool.GetProperty("role").GetString() == "tool", "第四條應為 tool");
		T(Tool.GetProperty("tool_call_id").GetString() == "call_1", "工具結果要靠 tool_call_id 配回調用");
		T(Tool.GetProperty("content").GetString() == "ok", "工具結果正文錯");
		return NIL;
	}

	public partial async Task<nil> ReqBody_Images_DataUrl(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Req = new LlmReq{
			Msgs = [
				new LlmMsg{
					Role = EMsgRole.User,
					Text = "看圖",
					Images = [new ImgIn{ MediaType = "image/png", Base64 = "QUJD" }],
				},
			],
		};

		await LlmTestKit.Collect(Svc.Stream(Req, default), default);

		using var Doc = JsonDocument.Parse(Handler.ReqBodies[0]);
		var Content = Doc.RootElement.GetProperty("messages")[0].GetProperty("content");
		T(Content.ValueKind == JsonValueKind.Array, "帶圖片時 content 必須是陣列");
		T(Content.GetArrayLength() == 2, $"應有文字與圖片兩段，實際 {Content.GetArrayLength()} 段");
		T(Content[0].GetProperty("type").GetString() == "text", "第一段應為文字");
		T(Content[0].GetProperty("text").GetString() == "看圖", "文字內容錯");
		T(Content[1].GetProperty("type").GetString() == "image_url", "第二段應為圖片");
		T(
			Content[1].GetProperty("image_url").GetProperty("url").GetString() == "data:image/png;base64,QUJD"
			, "圖片必須是 data URL"
		);
		return NIL;
	}

	public partial async Task<nil> ReqBody_Tools_ParamsSchema(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Req = new LlmReq{
			Msgs = [new LlmMsg{ Role = EMsgRole.User, Text = "tool" }],
			Tools = [
				new ToolDef{
					Name = "read",
					Description = "讀檔",
					ParamsSchemaJson = """{"type":"object","properties":{"path":{"type":"string"}}}""",
				},
			],
		};

		await LlmTestKit.Collect(Svc.Stream(Req, default), default);

		using var Doc = JsonDocument.Parse(Handler.ReqBodies[0]);
		var Tools = Doc.RootElement.GetProperty("tools");
		T(Tools.GetArrayLength() == 1, "應有一個工具聲明");
		var Fn = Tools[0].GetProperty("function");
		T(Tools[0].GetProperty("type").GetString() == "function", "工具型別固定為 function");
		T(Fn.GetProperty("name").GetString() == "read", "工具名錯");
		T(Fn.GetProperty("description").GetString() == "讀檔", "工具說明錯");
		var Params = Fn.GetProperty("parameters");
		T(Params.ValueKind == JsonValueKind.Object, "parameters 必須是物件而不是字串");
		T(Params.GetProperty("type").GetString() == "object", "Schema 應原樣帶上");
		T(
			Params.GetProperty("properties").GetProperty("path").GetProperty("type").GetString() == "string"
			, "Schema 的巢狀欄位應完整帶上"
		);
		return NIL;
	}

	public partial async Task<nil> ReqBody_OptionalParams(obj? O){
		var T = Assert.IsTrue;
		var Handler = new FakeHttpHandler();
		Handler.Resps.Enqueue(new FakeHttpResp{
			Body = LlmTestKit.MkSse(
				"""{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}"""
			),
		});
		var Svc = LlmTestKit.MkSvc(Handler);
		var Req = new LlmReq{
			// 模型名留空: 應回配置的預設模型。
			Msgs = [new LlmMsg{ Role = EMsgRole.User, Text = "opt" }],
			Temperature = 0.5,
			MaxOutTokens = 123,
		};

		await LlmTestKit.Collect(Svc.Stream(Req, default), default);

		using var Doc = JsonDocument.Parse(Handler.ReqBodies[0]);
		var Root = Doc.RootElement;
		T(Root.GetProperty("model").GetString() == "test-model", "模型名留空時應用配置的預設值");
		T(Root.GetProperty("temperature").GetDouble() == 0.5, "溫度錯");
		T(Root.GetProperty("max_tokens").GetInt32() == 123, "輸出上限錯");
		T(!Root.TryGetProperty("tools", out _), "空工具清單應整段省掉");
		T(Handler.ReqUris[0] == "http://fake.local/chat/completions", $"請求位址錯：{Handler.ReqUris[0]}");
		T(Handler.AuthHeaders[0] == "Bearer test-key", $"認證頭錯：{Handler.AuthHeaders[0]}");
		return NIL;
	}
}
