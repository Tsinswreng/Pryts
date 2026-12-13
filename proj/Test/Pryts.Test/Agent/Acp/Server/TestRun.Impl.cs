namespace Pryts.Test.Agent.Acp;

using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Test.Agent.Acp.Fakes;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpServer)}} 的端到端實現。")]
public partial class TestAcpServer {
	[Doc("整個用例的總時限; 任何一步卡住都當失敗, 不讓測試永遠掛著。")]
	static readonly TimeSpan CaseTimeout = TimeSpan.FromSeconds(20);

	public partial void RegisterRun() {
		this.AddTestCase(nameof(Run_HandshakePromptAndLifecycle), Run_HandshakePromptAndLifecycle!);
		this.AddTestCase(nameof(Run_CancelEndsTurn), Run_CancelEndsTurn!);
		this.AddTestCase(nameof(Run_UnsupportedAndBadInput), Run_UnsupportedAndBadInput!);
		this.AddTestCase(nameof(Run_ResumeFromStore), Run_ResumeFromStore!);
		this.AddTestCase(nameof(Run_EofStopsLoop), Run_EofStopsLoop!);
		this.AddTestCase(nameof(Run_DeleteRemovesSession), Run_DeleteRemovesSession!);
		this.AddTestCase(nameof(Run_DeleteRunningSession), Run_DeleteRunningSession!);
	}

	[Doc("""
	本測試共用的設定: 兩個可選模型、上下文窗口 1000。

	#Rtn[設定]
	""")]
	static AcpServerCfg MkCfg() {
		return new AcpServerCfg {
			ContextWindowTokens = 1000,
			ModelOptions = ["m1", "m2"],
			// 模擬宿主把配置裡的默認模型帶進來: 會話沒指定模型時, 公布的當前值就是它。
			DefaultModel = "m1",
		};
	}

	[Doc("""
	成形 `session/new` 的參數。

	#Prm[Cwd][工作目錄]
	#Prm[McpServersJson][`mcpServers` 的 JSON 陣列; 省略表示不帶]
	#Rtn[參數物件 JSON]
	""")]
	static str MkNewParams(str Cwd, str? McpServersJson = null) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.Cwd, Cwd);
			if (McpServersJson is not null) {
				W.WritePropertyName(AcpWire.McpServers);
				AcpJson.WriteRaw(W, McpServersJson);
			}
			W.WriteEndObject();
		});
	}

	[Doc("""
	成形 `session/prompt` 的參數。

	#Prm[SessId][會話 id]
	#Prm[BlocksJson][內容塊陣列的 JSON]
	#Rtn[參數物件 JSON]
	""")]
	static str MkPromptParams(str SessId, str BlocksJson) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionId, SessId);
			W.WritePropertyName(AcpWire.Prompt);
			AcpJson.WriteRaw(W, BlocksJson);
			W.WriteEndObject();
		});
	}

	[Doc("""
	成形只有文字的提示內容塊。

	#Prm[Text][文字]
	#Rtn[內容塊陣列 JSON]
	""")]
	static str MkTextBlocks(str Text) {
		return AcpJson.Write(W => {
			W.WriteStartArray();
			W.WriteStartObject();
			W.WriteString(AcpWire.ContentType, AcpUpdateKinds.TextBlock);
			W.WriteString(AcpWire.Text, Text);
			W.WriteEndObject();
			W.WriteEndArray();
		});
	}

	[Doc("""
	從一行回應取出錯誤碼。

	#Prm[Line][回應的一行]
	#Rtn[錯誤碼; 沒有 error 欄位時回 0]
	""")]
	static i32 ErrCodeOf(str Line) {
		using var Doc = JsonDocument.Parse(Line);
		return Doc.RootElement.TryGetProperty(AcpWire.Error, out var Err)
			? Err.GetProperty(AcpWire.Code).GetInt32()
			: 0;
	}

	[Doc("""
	從一行 `session/update` 通知取出更新種類。

	#Prm[Line][通知的一行]
	#Rtn[更新種類]
	""")]
	static str UpdateKindOf(str Line) {
		using var Doc = JsonDocument.Parse(Line);
		return Doc.RootElement
			.GetProperty(AcpWire.Params)
			.GetProperty(AcpWire.Update)
			.GetProperty(AcpWire.SessionUpdateKind)
			.GetString() ?? "";
	}

	[Doc("""
	從一行 `session/update` 通知取出更新物件本身(解析後的文件, 呼叫方負責 Dispose)。

	#Prm[Line][通知的一行]
	#Rtn[更新物件的文件]
	""")]
	static JsonDocument UpdateOf(str Line) {
		using var Doc = JsonDocument.Parse(Line);
		return JsonDocument.Parse(
			Doc.RootElement.GetProperty(AcpWire.Params).GetProperty(AcpWire.Update).GetRawText()
		);
	}

	[Doc($$"""
	取一條指定 id 的回應: 先看之前跳過的通知裡有沒有它, 沒有才繼續讀。

	*為何需要*: 兩個請求並行時, 後面的回應可能先到; 若第一次讀取把它當成「別人的通知」丢掉,
	第二次就永遠等不到。測試裡把 Seen 共用起來, 兩邊都先查再讀。
	""")]
	static async Task<str> ReadOrTake(AcpTestClient Client, IList<str> Seen, str Id, CT Ct) {
		foreach (var Line in Seen) {
			using var Doc = JsonDocument.Parse(Line);
			if (Doc.RootElement.TryGetProperty(AcpWire.Id, out var IdEl) && IdEl.GetRawText() == Id) {
				Seen.Remove(Line);
				return Line;
			}
		}
		return await Client.ReadUntilId(Id, Seen, Ct);
	}

	[Doc("""
	跑完握手與建會話, 回傳會話 id。

	#Prm[Client][測試客戶端]
	#Prm[Cwd][工作目錄]
	#Prm[Ct][取消令牌]
	#Rtn[會話 id]
	""")]
	static async Task<str> HandshakeAndNew(AcpTestClient Client, str Cwd, CT Ct) {
		// 1: initialize; 斷言本端公布的版本與能力。
		await Client.Send(AcpTestClient.MkRequest(1, AcpMethods.Initialize, "{}"), Ct);
		var InitLine = await Client.ReadUntilId("1", [], Ct);
		using (var Init = JsonDocument.Parse(InitLine)) {
			var Root = Init.RootElement.GetProperty(AcpWire.Result);
			Assert.IsTrue(
				Root.GetProperty(AcpWire.ProtocolVersion).GetInt32() == AcpMethods.ProtocolVersion
				, "the negotiated protocol version is 1"
			);
			var Caps = Root.GetProperty(AcpWire.AgentCapabilities);
			Assert.IsTrue(Caps.GetProperty("promptCapabilities").GetProperty("image").GetBoolean(), "images are accepted");
			Assert.IsTrue(!Caps.GetProperty("loadSession").GetBoolean(), "session/load is not advertised");
			var Lifecycle = Caps.GetProperty("sessionCapabilities");
			Assert.IsTrue(
				Lifecycle.TryGetProperty("list", out _)
				&& Lifecycle.TryGetProperty("resume", out _)
				&& Lifecycle.TryGetProperty("close", out _)
				&& Lifecycle.TryGetProperty("delete", out _)
				, "list, resume, close and delete are advertised"
			);
			Assert.IsTrue(
				Root.GetProperty(AcpWire.AgentInfo).GetProperty(AcpWire.Name).GetString() == "Pryts"
				, "agentInfo names the agent"
			);
		}

		// 2: session/new; 回應要帶 sessionId 與完整的配置選項。
		await Client.Send(AcpTestClient.MkRequest(2, AcpMethods.SessionNew, MkNewParams(Cwd)), Ct);
		var NewLine = await Client.ReadUntilId("2", [], Ct);
		using var New = JsonDocument.Parse(NewLine);
		var SessionId = New.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.SessionId).GetString() ?? "";
		Assert.IsTrue(SessionId.Length > 0, "the new session has an id");
		var Options = New.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.ConfigOptions);
		Assert.IsTrue(
			Options.GetArrayLength() == 1
			&& Options[0].GetProperty(AcpWire.Id).GetString() == AcpWire.ConfigModelId
			, "exactly one config option (model) is published"
		);
		Assert.IsTrue(
			Options[0].GetProperty(AcpWire.CurrentValue).GetString() == "m1"
			, "the host default model is published as the current value"
		);
		Assert.IsTrue(
			Options[0].GetProperty(AcpWire.Options).GetArrayLength() == 2
			, "the host model list is published as selectable values"
		);
		return SessionId;
	}

	[Doc("""
	送一輪提示, 回傳回應那一行; 沿途的更新通知收進 Seen。

	#Prm[Client][測試客戶端]
	#Prm[Id][請求 id]
	#Prm[SessId][會話 id]
	#Prm[BlocksJson][內容塊 JSON]
	#Prm[Seen][沿途通知]
	#Prm[Ct][取消令牌]
	#Rtn[回應那一行]
	""")]
	static async Task<str> Prompt(AcpTestClient Client, i64 Id, str SessId, str BlocksJson, IList<str> Seen, CT Ct) {
		await Client.Send(
			AcpTestClient.MkRequest(Id, AcpMethods.SessionPrompt, MkPromptParams(SessId, BlocksJson))
			, Ct
		);
		return await Client.ReadUntilId(Id.ToString(System.Globalization.CultureInfo.InvariantCulture), Seen, Ct);
	}

	public partial async Task<obj?> Run_HandshakePromptAndLifecycle(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Store = new FakeSessionStore();
		var Svc = new FakeAgentSvc { Store = Store };
		// 1: 腳本: 兩段文字、一次工具調用、思考、工具結果、用量。
		Svc.OnPrompt = async (Req, Sink, Token) => {
			await Sink!.OnDelta(new AgentDelta { Kind = EAgentDeltaKind.AssistantStart, SessId = Req.SessId }, Token);
			await Sink.OnDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "Hel", SessId = Req.SessId }, Token);
			await Sink.OnDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "lo", SessId = Req.SessId }, Token);
			await Sink.OnEv(new SessEv {
				Type = ESessEvType.ToolCall,
				ToolCallId = "c1",
				ToolName = "read_file",
				ArgsJson = """{"path":"a.txt"}""",
			}, Token);
			await Sink.OnDelta(new AgentDelta { Kind = EAgentDeltaKind.Thinking, Text = "thinking", SessId = Req.SessId }, Token);
			await Sink.OnEv(new SessEv { Type = ESessEvType.ToolResult, ToolCallId = "c1", Result = "ok" }, Token);
			await Sink.OnEv(new SessEv { Type = ESessEvType.Usage, InTokens = 1234 }, Token);
			await Sink.OnDelta(new AgentDelta { Kind = EAgentDeltaKind.AssistantEnd, SessId = Req.SessId }, Token);
			return AcpStopReason.EngineEndTurn;
		};

		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);
		var Cwd = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());

		try {
			// 2: 握手 + 建會話。
			var SessId = await HandshakeAndNew(Client, Cwd, Ct);

			// 3: 跑一輪, 確認更新種類的順序與內容。
			var Seen = new List<str>();
			var PromptLine = await Prompt(
				Client, 3, SessId,
				"""[{"type":"text","text":"hello world"},{"type":"image","data":"aGk=","mimeType":"image/png"}]""",
				Seen, Ct
			);
			T(Seen.Count == 6, $"expected 6 session/update notifications, got {Seen.Count}");
			T(UpdateKindOf(Seen[0]) == AcpUpdateKinds.AgentMessageChunk, "the first update is a message chunk");
			T(UpdateKindOf(Seen[2]) == AcpUpdateKinds.ToolCall, "the tool call follows the text");
			T(UpdateKindOf(Seen[3]) == AcpUpdateKinds.AgentThoughtChunk, "thinking is a separate update");
			T(UpdateKindOf(Seen[4]) == AcpUpdateKinds.ToolCallUpdate, "the tool result updates the call");
			T(UpdateKindOf(Seen[5]) == AcpUpdateKinds.UsageUpdate, "usage comes last in this script");

			using (var ToolCall = UpdateOf(Seen[2])) {
				var Root = ToolCall.RootElement;
				T(Root.GetProperty(AcpWire.Title).GetString() == "read_file", "the tool title is the tool name");
				T(Root.GetProperty(AcpWire.Kind).GetString() == "read", "read_file is projected as kind=read");
				T(Root.GetProperty(AcpWire.Status).GetString() == AcpUpdateKinds.StatusInProgress, "the call is in progress");
			}
			using (var Result = UpdateOf(Seen[4])) {
				T(
					Result.RootElement.GetProperty(AcpWire.Status).GetString() == AcpUpdateKinds.StatusCompleted
					, "the result completes the call"
				);
			}
			using (var Usage = UpdateOf(Seen[5])) {
				T(Usage.RootElement.GetProperty(AcpWire.Used).GetInt64() == 1234, "usage reports the input tokens");
				T(Usage.RootElement.GetProperty(AcpWire.Size).GetInt64() == 1000, "usage reports the configured window");
			}

			// 4: prompt 的回應是最終停止原因, 不是其中一條更新。
			using (var PromptDoc = JsonDocument.Parse(PromptLine)) {
				T(
					PromptDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.StopReason).GetString()
					== AcpStopReason.EndTurn
					, "the prompt response carries the stop reason"
				);
			}
			// 5: 文字與圖片都要原樣帶到引擎。
			T(Svc.Prompts.Count == 1, "the engine saw exactly one prompt");
			T(Svc.Prompts[0].Text == "hello world", $"the text reached the engine, got {Svc.Prompts[0].Text}");
			T(Svc.Prompts[0].Images is { Count: 1 }, "the image reached the engine");
			T(Svc.Prompts[0].Images![0].MediaType == "image/png", "the image media type is preserved");

			// 6: list 看到剛建的會話。
			await Client.Send(AcpTestClient.MkRequest(4, AcpMethods.SessionList, "{}"), Ct);
			var ListLine = await Client.ReadUntilId("4", [], Ct);
			using (var ListDoc = JsonDocument.Parse(ListLine)) {
				var Sessions = ListDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.Sessions);
				T(Sessions.GetArrayLength() == 1, "the persisted session is listed");
				T(Sessions[0].GetProperty(AcpWire.SessionId).GetString() == SessId, "the listed id matches");
				T(Sessions[0].GetProperty(AcpWire.Cwd).GetString() == Cwd, "the listed working directory matches");
			}

			// 7: 切換模型; 下一輪要把它帶進引擎。
			var SetParams = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, SessId);
				W.WriteString(AcpWire.ConfigId, AcpWire.ConfigModelId);
				W.WriteString(AcpWire.Value, "m2");
				W.WriteEndObject();
			});
			await Client.Send(AcpTestClient.MkRequest(5, AcpMethods.SessionSetConfigOption, SetParams), Ct);
			var SetLine = await Client.ReadUntilId("5", [], Ct);
			using (var SetDoc = JsonDocument.Parse(SetLine)) {
				T(
					SetDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.ConfigOptions)[0]
						.GetProperty(AcpWire.CurrentValue).GetString() == "m2"
					, "the model option reflects the new value"
				);
			}
			await Prompt(Client, 6, SessId, MkTextBlocks("again"), [], Ct);
			T(Svc.Prompts.Count == 2, "the second prompt reached the engine");
			T(Svc.Prompts[1].Model == "m2", $"the selected model is used for the next turn, got {Svc.Prompts[1].Model}");

			// 8: close 之後持久化的會話仍在, 但本連線不再持有它。
			await Client.Send(
				AcpTestClient.MkRequest(7, AcpMethods.SessionClose, AcpTestClient.MkSessParams(SessId)), Ct
			);
			var CloseLine = await Client.ReadUntilId("7", [], Ct);
			T(ErrCodeOf(CloseLine) == 0, "closing an active session succeeds");
			T(Store.Metas.Count == 1, "closing does not delete the persisted session");

			// 9: 關閉輸入, 連線應在時限內結束。
			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}
}
