namespace Pryts.Test.Agent.Acp;

using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Test.Agent.Acp.Fakes;
using Tsinswreng.CsTreeTest;

[Doc("""
{{nameof(TestAcpServer)}} 的取消、錯誤與生命週期用例。

*為何與主流程分開一個檔*: 主流程驗的是「正常走完」,
這裡驗的是「不正常時協議仍然說得清楚」——兩者的失敗模式不同。
""")]
public partial class TestAcpServer {
	public partial async Task<obj?> Run_CancelEndsTurn(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Svc = new FakeAgentSvc();
		var Store = new FakeSessionStore();
		// 1: 引擎一直跑到被取消為止。
		Svc.OnPrompt = async (Req, Sink, Token) => {
			await Task.Delay(Timeout.InfiniteTimeSpan, Token);
			return AcpStopReason.EngineEndTurn;
		};

		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);
		var Cwd = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());

		try {
			// 2: 建會話後開始一輪。
			var SessId = await HandshakeAndNew(Client, Cwd, Ct);
			await Client.Send(
				AcpTestClient.MkRequest(3, AcpMethods.SessionPrompt, MkPromptParams(SessId, MkTextBlocks("run")))
				, Ct
			);
			await Svc.PromptStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);

			// 3: 同一會話再送一輪必須被拒(協議規定一次一輪)。
			await Client.Send(
				AcpTestClient.MkRequest(4, AcpMethods.SessionPrompt, MkPromptParams(SessId, MkTextBlocks("again")))
				, Ct
			);
			var BusyLine = await Client.ReadUntilId("4", [], Ct);
			T(ErrCodeOf(BusyLine) == AcpErrCode.InvalidParams, $"a concurrent prompt is rejected, got {ErrCodeOf(BusyLine)}");

			// 4: 送 cancel; 進行中的那一輪要以 cancelled 結束, 而不是錯誤。
			await Client.Send(
				AcpTestClient.MkNotification(AcpMethods.SessionCancel, AcpTestClient.MkSessParams(SessId))
				, Ct
			);
			var CancelledLine = await Client.ReadUntilId("3", [], Ct);
			using (var Doc = JsonDocument.Parse(CancelledLine)) {
				T(
					Doc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.StopReason).GetString()
					== AcpStopReason.Cancelled
					, "a cancelled turn answers with stopReason=cancelled"
				);
			}
			// 5: 引擎也要收到取消, 否則它會在背景繼續燒 token。
			T(Svc.CancelledSessIds.Contains(SessId), "the engine was told to cancel");

			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}

	public partial async Task<obj?> Run_UnsupportedAndBadInput(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Svc = new FakeAgentSvc();
		var Store = new FakeSessionStore();
		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);

		try {
			// 1: 壞 JSON: 解析錯誤, id 為 null。
			await Client.Send("{not json", Ct);
			var BadLine = await Client.ReadLine(Ct) ?? "";
			T(ErrCodeOf(BadLine) == AcpErrCode.ParseError, $"broken JSON yields -32700, got {ErrCodeOf(BadLine)}");

			// 2: 已知但不支援的方法: -32601 且帶上原因與方法名。
			await Client.Send(
				AcpTestClient.MkRequest(1, "session/load", AcpTestClient.MkSessParams("s1")), Ct
			);
			var LoadLine = await Client.ReadUntilId("1", [], Ct);
			T(ErrCodeOf(LoadLine) == AcpErrCode.MethodNotFound, "session/load is refused");
			using (var LoadDoc = JsonDocument.Parse(LoadLine)) {
				var Err = LoadDoc.RootElement.GetProperty(AcpWire.Error);
				T(
					(Err.GetProperty(AcpWire.Message).GetString() ?? "").Contains("Replay", StringComparison.Ordinal)
					, "the refusal explains why"
				);
				T(
					Err.GetProperty(AcpWire.Data).GetProperty(AcpWire.Method).GetString() == "session/load"
					, "the refusal names the method"
				);
			}

			// 3: 完全不認識的方法: 同樣 -32601, 用通用原因。
			await Client.Send(AcpTestClient.MkRequest(2, "foo/bar", "{}"), Ct);
			var UnknownLine = await Client.ReadUntilId("2", [], Ct);
			T(ErrCodeOf(UnknownLine) == AcpErrCode.MethodNotFound, "an unknown method is refused");
			using (var UnknownDoc = JsonDocument.Parse(UnknownLine)) {
				T(
					UnknownDoc.RootElement.GetProperty(AcpWire.Error).GetProperty(AcpWire.Message).GetString()
					== AcpTexts.UnknownMethod
					, "the generic reason is used for unknown methods"
				);
			}

			// 4: 非空 mcpServers 與相對 cwd 都是 -32602。
			var Cwd = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());
			await Client.Send(
				AcpTestClient.MkRequest(3, AcpMethods.SessionNew, MkNewParams(Cwd, """[{"command":"npx"}]""")), Ct
			);
			T(ErrCodeOf(await Client.ReadUntilId("3", [], Ct)) == AcpErrCode.InvalidParams, "MCP servers are refused explicitly");
			await Client.Send(
				AcpTestClient.MkRequest(4, AcpMethods.SessionNew, MkNewParams("relative/path")), Ct
			);
			T(ErrCodeOf(await Client.ReadUntilId("4", [], Ct)) == AcpErrCode.InvalidParams, "a relative cwd is refused");

			// 5: 建一個正常會話, 再用它驗未知的配置選項與未知會話。
			await Client.Send(AcpTestClient.MkRequest(5, AcpMethods.SessionNew, MkNewParams(Cwd)), Ct);
			var NewLine = await Client.ReadUntilId("5", [], Ct);
			using var NewDoc = JsonDocument.Parse(NewLine);
			var SessId = NewDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.SessionId).GetString() ?? "";

			var SetParams = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, SessId);
				W.WriteString(AcpWire.ConfigId, "reasoning_effort");
				W.WriteString(AcpWire.Value, "high");
				W.WriteEndObject();
			});
			await Client.Send(AcpTestClient.MkRequest(6, AcpMethods.SessionSetConfigOption, SetParams), Ct);
			T(
				ErrCodeOf(await Client.ReadUntilId("6", [], Ct)) == AcpErrCode.InvalidParams
				, "unknown config options are refused, not silently accepted"
			);

			await Client.Send(
				AcpTestClient.MkRequest(7, AcpMethods.SessionClose, AcpTestClient.MkSessParams("nope")), Ct
			);
			T(ErrCodeOf(await Client.ReadUntilId("7", [], Ct)) == AcpErrCode.ResourceNotFound, "closing an unknown session is -32002");

			await Client.Send(
				AcpTestClient.MkRequest(8, AcpMethods.SessionPrompt, MkPromptParams("nope", MkTextBlocks("x"))), Ct
			);
			T(ErrCodeOf(await Client.ReadUntilId("8", [], Ct)) == AcpErrCode.ResourceNotFound, "prompting an unknown session is -32002");

			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}

	public partial async Task<obj?> Run_ResumeFromStore(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Svc = new FakeAgentSvc();
		var Store = new FakeSessionStore();
		// 1: 先放一個已持久化的會話, 假裝是上一個行程留下的。
		//    工作目錄取平台的暫存目錄: ACP 要求絕對路徑, 而「絕對」的形狀各平臺不同。
		var OldCwd = System.IO.Path.TrimEndingDirectorySeparator(
			System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-old")
		);
		var OtherCwd = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-other");
		Store.Metas.Add(new SessMeta {
			Id = "sess-old",
			Cwd = OldCwd,
			Title = "Old",
			CreatedAt = 1_700_000_000_000,
			UpdatedAt = 1_700_000_100_000,
			Model = "m1",
		});

		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);

		try {
			// 2: 正常恢復: 回的配置選項要反映持久化的模型。
			var ResumeParams = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, "sess-old");
				W.WriteString(AcpWire.Cwd, OldCwd);
				W.WriteEndObject();
			});
			await Client.Send(AcpTestClient.MkRequest(1, AcpMethods.SessionResume, ResumeParams), Ct);
			var ResumeLine = await Client.ReadUntilId("1", [], Ct);
			using (var ResumeDoc = JsonDocument.Parse(ResumeLine)) {
				T(ErrCodeOf(ResumeLine) == 0, $"resuming a persisted session succeeds, got {ResumeLine}");
				T(
					ResumeDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.ConfigOptions)[0]
						.GetProperty(AcpWire.CurrentValue).GetString() == "m1"
					, "the stored model is restored"
				);
			}

			// 3: cwd 不一致必須拒絕: 工作目錄不同就不是同一個會話。
			var WrongCwd = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, "sess-old");
				W.WriteString(AcpWire.Cwd, OtherCwd);
				W.WriteEndObject();
			});
			await Client.Send(AcpTestClient.MkRequest(2, AcpMethods.SessionResume, WrongCwd), Ct);
			T(ErrCodeOf(await Client.ReadUntilId("2", [], Ct)) == AcpErrCode.InvalidParams, "a mismatched cwd is refused");

			// 4: 不存在的會話回 -32002。
			var Missing = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, "sess-missing");
				W.WriteString(AcpWire.Cwd, OldCwd);
				W.WriteEndObject();
			});
			await Client.Send(AcpTestClient.MkRequest(3, AcpMethods.SessionResume, Missing), Ct);
			T(ErrCodeOf(await Client.ReadUntilId("3", [], Ct)) == AcpErrCode.ResourceNotFound, "an unknown session is -32002");

			// 5: list 要帶標題與 ISO 8601 的 updatedAt。
			await Client.Send(AcpTestClient.MkRequest(4, AcpMethods.SessionList, "{}"), Ct);
			var ListLine = await Client.ReadUntilId("4", [], Ct);
			using (var ListDoc = JsonDocument.Parse(ListLine)) {
				var Info = ListDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.Sessions)[0];
				T(Info.GetProperty(AcpWire.Title).GetString() == "Old", "the title is listed");
				var UpdatedAt = Info.GetProperty(AcpWire.UpdatedAt).GetString() ?? "";
				T(UpdatedAt.EndsWith('Z'), $"updatedAt is ISO 8601 UTC, got {UpdatedAt}");
			}

			// 6: 可按 cwd 過濾; 不符的 cwd 要回空清單。
			var ListByCwd = AcpJson.Write(W => {
				W.WriteStartObject();
				W.WriteString(AcpWire.Cwd, System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-nowhere"));
				W.WriteEndObject();
			});
			await Client.Send(AcpTestClient.MkRequest(5, AcpMethods.SessionList, ListByCwd), Ct);
			var FilteredLine = await Client.ReadUntilId("5", [], Ct);
			using (var FilteredDoc = JsonDocument.Parse(FilteredLine)) {
				T(
					FilteredDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.Sessions).GetArrayLength() == 0
					, "the cwd filter is applied"
				);
			}

			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}

	public partial async Task<obj?> Run_DeleteRemovesSession(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Store = new FakeSessionStore();
		var Svc = new FakeAgentSvc { Store = Store };
		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);
		var Cwd = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());

		try {
			// 1: 建會話, 確認 list 看得到。
			var SessId = await HandshakeAndNew(Client, Cwd, Ct);
			await Client.Send(AcpTestClient.MkRequest(3, AcpMethods.SessionList, "{}"), Ct);
			using (var Before = JsonDocument.Parse(await Client.ReadUntilId("3", [], Ct))) {
				T(
					Before.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.Sessions).GetArrayLength() == 1
					, "the new session is listed before deletion"
				);
			}

			// 2: 刪除成功回空結果。
			await Client.Send(
				AcpTestClient.MkRequest(4, AcpMethods.SessionDelete, AcpTestClient.MkSessParams(SessId)), Ct
			);
			var DeleteLine = await Client.ReadUntilId("4", [], Ct);
			T(ErrCodeOf(DeleteLine) == 0, $"deleting a session succeeds, got {DeleteLine}");
			T(Store.Metas.Count == 0, "the persisted session is gone");

			// 3: 刪完之後 list 看不到; 刪第二次回 -32002。
			await Client.Send(AcpTestClient.MkRequest(5, AcpMethods.SessionList, "{}"), Ct);
			using (var After = JsonDocument.Parse(await Client.ReadUntilId("5", [], Ct))) {
				T(
					After.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.Sessions).GetArrayLength() == 0
					, "the deleted session is no longer listed"
				);
			}
			await Client.Send(
				AcpTestClient.MkRequest(6, AcpMethods.SessionDelete, AcpTestClient.MkSessParams(SessId)), Ct
			);
			T(
				ErrCodeOf(await Client.ReadUntilId("6", [], Ct)) == AcpErrCode.ResourceNotFound
				, "deleting an unknown session is -32002"
			);

			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}

	public partial async Task<obj?> Run_DeleteRunningSession(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Store = new FakeSessionStore();
		var Svc = new FakeAgentSvc { Store = Store };
		// 1: 引擎一直跑到被取消為止, 用來驗「刪除會先取消該輪」。
		Svc.OnPrompt = async (Req, Sink, Token) => {
			await Task.Delay(Timeout.InfiniteTimeSpan, Token);
			return AcpStopReason.EngineEndTurn;
		};
		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);
		var Cwd = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());

		try {
			// 2: 開一輪並等它真的進到引擎裡。
			var SessId = await HandshakeAndNew(Client, Cwd, Ct);
			await Client.Send(
				AcpTestClient.MkRequest(3, AcpMethods.SessionPrompt, MkPromptParams(SessId, MkTextBlocks("run")))
				, Ct
			);
			await Svc.PromptStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);

			// 3: 刪除正在跑的會話: 必須先取消再刪, 且刪除本身要成功。
			//    兩個回應可能任意順序到達, 故共用一份 Seen: 先到的先收, 另一個之後再取。
			var Seen = new List<str>();
			await Client.Send(
				AcpTestClient.MkRequest(4, AcpMethods.SessionDelete, AcpTestClient.MkSessParams(SessId)), Ct
			);
			T(
				ErrCodeOf(await ReadOrTake(Client, Seen, "4", Ct)) == 0
				, "deleting a running session succeeds"
			);

			// 4: 進行中的那一輪以 cancelled 收尾, 引擎也收到取消。
			using (var PromptDoc = JsonDocument.Parse(await ReadOrTake(Client, Seen, "3", Ct))) {
				T(
					PromptDoc.RootElement.GetProperty(AcpWire.Result).GetProperty(AcpWire.StopReason).GetString()
					== AcpStopReason.Cancelled
					, "the running turn ends as cancelled"
				);
			}
			T(Svc.CancelledSessIds.Contains(SessId), "the engine was told to cancel");
			T(Store.Metas.Count == 0, "the session is deleted");

			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}

	public partial async Task<obj?> Run_EofStopsLoop(obj? O) {
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource(CaseTimeout);
		var Ct = Cts.Token;
		var Svc = new FakeAgentSvc();
		var Store = new FakeSessionStore();
		// 1: 引擎跑到被取消為止, 用來驗證 EOF 會把它收掉。
		Svc.OnPrompt = async (Req, Sink, Token) => {
			await Task.Delay(Timeout.InfiniteTimeSpan, Token);
			return AcpStopReason.EngineEndTurn;
		};

		var Client = new AcpTestClient();
		var Server = new AcpServer(Svc, Store, MkCfg());
		var Run = Server.Run(Client.In, Client.Out, Ct);
		var Cwd = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetTempPath());

		try {
			// 2: 開始一輪後直接關閉輸入。
			var SessId = await HandshakeAndNew(Client, Cwd, Ct);
			await Client.Send(
				AcpTestClient.MkRequest(3, AcpMethods.SessionPrompt, MkPromptParams(SessId, MkTextBlocks("run")))
				, Ct
			);
			await Svc.PromptStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);

			// 3: EOF; Run 必須在時限內返回(不能永遠等引擎)。
			Client.CloseInput();
			await Run.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
			// 4: 收尾時引擎也收到取消, 否則行程關不掉。
			T(Svc.CancelledSessIds.Contains(SessId), "EOF cancels the running turn");
		} finally {
			Client.CloseInput();
			Cts.Cancel();
		}
		return NIL;
	}
}
