namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpServer)}} 的實現。")]
public partial class AcpServer {
	public partial AcpServer(IAgentSvc Svc, ISessionStore Store, AcpServerCfg? Cfg) {
		// 1: 引擎與持久化都是必需的; 沒有它們就沒有任何會話可以誠實地服務。
		this.Svc = Svc ?? throw new ArgumentNullException(nameof(Svc));
		this.Store = Store ?? throw new ArgumentNullException(nameof(Store));
		this.Cfg = Cfg ?? new AcpServerCfg();
		this.Sessions = new AcpSessRegistry();
		// 2: 方法處理器持有同一份登記簿, 兩者看到的會話狀態才是同一份。
		_Handlers = new AcpMethodHandlers(this.Svc, this.Store, this.Sessions, this.Cfg);
	}

	public partial async Task Run(Stream In, Stream Out, CT Ct) {
		// 1: 讀寫兩端都在這裡建立; AcpOut 負責序列化寫入, 讀取器負責切行。
		var Reader = new AcpLineReader(In, Cfg.MaxLineBytes);
		var Sink = new AcpOut(Out);
		// 2: 在飛請求共用一個可取消的令牌: 收尾時要能把它們一併叫停,
		//    而不是只等它們自己想通。與連線令牌串聯, 外部取消同樣生效。
		using var InflightCts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		// 3: 跑到 EOF 或外部取消。
		await Loop(Reader, Sink, InflightCts.Token).ConfigureAwait(false);
		// 4: 收尾; 即使讀取因取消而中斷, 在飛的請求也要有機會把回應寫完(有上限)。
		await Drain(Sink, InflightCts, Ct).ConfigureAwait(false);
	}

	private partial async Task Loop(AcpLineReader Reader, IAcpOut Out, CT Ct) {
		while (!Ct.IsCancellationRequested) {
			// 1: 讀一行; 取消時安靜結束, 不當成錯誤。
			AcpLine? Line;
			try {
				Line = await Reader.ReadAsync(Ct).ConfigureAwait(false);
			} catch (OperationCanceledException) {
				break;
			}

			// 2: EOF: 客戶端關了輸入, 等於斷線。
			if (Line is null) {
				break;
			}

			// 3: 超長行: 內容已被丟棄, 只能回一個解析錯誤, 連線繼續。
			if (Line.TooLong) {
				await SendErr(
					Out, default, AcpErrCode.ParseError
					, $"A line exceeded the {Cfg.MaxLineBytes} byte limit and was discarded."
					, Ct
				).ConfigureAwait(false);
				continue;
			}

			// 4: 空行不是訊息; 協議以換行分訊, 客戶端偶爾會補空行, 忽略即可。
			var Text = Line.Text ?? "";
			if (Text.Length == 0) {
				continue;
			}

			// 5: 分類後各自處理。
			var Msg = AcpCodec.Parse(Text);
			switch (Msg.Kind) {
				case EAcpInKind.Invalid:
					await SendErr(Out, default, Msg.ErrCode, Msg.ErrMsg ?? "", Ct).ConfigureAwait(false);
					break;
				case EAcpInKind.Response:
					// 本端不主動發請求, 收到回應代表客戶端搞錯了; 記錄但不回應(回應會造成死循環)。
					AppLog.Warn($"{nameof(AcpServer)}: ignored an unexpected response message from the client.");
					break;
				case EAcpInKind.Notification:
					HandleNotification(Msg);
					break;
				case EAcpInKind.Request:
					Dispatch(Msg, Out, Ct);
					break;
			}
		}
	}

	partial void Dispatch(AcpInMsg Msg, IAcpOut Out, CT Ct) {
		// 1: 丢到執行緒池: prompt 可能要跑很久, 讀取迴圈不能被它卡住。
		var Job = HandleRequest(Msg, Out, Ct);
		lock (_InflightLock) {
			_Inflight.Add(Job);
		}
		// 2: 完成後把自己移出在飛清單; 用 ContinueWith 是為了不讓例外影響移除。
		_ = Job.ContinueWith(
			Done => {
				lock (_InflightLock) {
					_Inflight.Remove(Done);
				}
			}
			, CancellationToken.None
			, TaskContinuationOptions.ExecuteSynchronously
			, TaskScheduler.Default
		);
	}

	private partial async Task HandleRequest(AcpInMsg Msg, IAcpOut Out, CT Ct) {
		var Method = Msg.Method ?? "";
		var Call = new AcpCall { Id = Msg.Id, Params = Msg.Params, Out = Out };

		// 1: 找處理器; 找不到時區分「已知不支援」與「不認識」, 兩種都回 -32601 但原因不同。
		var Fn = _Handlers.Find(Method);
		if (Fn is null) {
			var Reason = AcpUnsupportedMethods.FindReason(Method) ?? AcpTexts.UnknownMethod;
			await Out.SendLine(
				AcpCodec.MkErr(Msg.Id, AcpErrCode.MethodNotFound, Reason, MkErrData(Method))
				, Ct
			).ConfigureAwait(false);
			return;
		}

		// 2: 跑處理器; 方法層的錯誤走回傳值, 程式缺陷才走例外。
		AcpMethodRtn Rtn;
		try {
			Rtn = await Fn(Call, Ct).ConfigureAwait(false);
		} catch (OperationCanceledException) {
			// 2.1: 連線正在關閉: 不再回(客戶端已經走了), 也不記成錯誤。
			return;
		} catch (ArgumentException Ex) {
			// 2.2: 引擎把「呼叫方給錯參數」(空會話 id、空提示、會話不存在、事件 id 找不到)
			//      一律表達成 ArgumentException; 對協議而言這是參數不合法, 故回 -32602。
			//      會話不存在更精確的碼是 -32002, 但引擎沒有專用型別, 見 SvcAgent 的 Msg* 說明。
			AppLog.Warn($"{nameof(AcpServer)}: {Method} rejected: {Ex.Message}");
			Rtn = AcpMethodRtn.Err(AcpErrCode.InvalidParams, Ex.Message);
		} catch (Exception Ex) {
			// 2.3: 程式缺陷: 記錄到 stderr, 給客戶端一個 -32603 而不是讓連線斷掉。
			AppLog.Error(Ex, $"{nameof(AcpServer)}: {Method} failed.");
			Rtn = AcpMethodRtn.Err(AcpErrCode.InternalError, Ex.Message);
		}

		// 3: 成形並寫回回應; result 為空時給空物件, 免得寫出 `"result": null`。
		var Line = Rtn.IsErr
			? AcpCodec.MkErr(Msg.Id, Rtn.ErrCode, Rtn.ErrMsg!, Rtn.ErrDataJson)
			: AcpCodec.MkResult(Msg.Id, Rtn.ResultJson ?? "{}");
		await Out.SendLine(Line, Ct).ConfigureAwait(false);
	}

	partial void HandleNotification(AcpInMsg Msg) {
		// 1: 目前只認 session/cancel; 其餘通知(含 $/ 開頭的擴展通知)按協議可以忽略。
		if (Msg.Method != AcpMethods.SessionCancel) {
			return;
		}
		var P = new AcpParams(Msg.Params);
		if (!P.TryStr(AcpWire.SessionId, out var SessId) || SessId.Length == 0) {
			return;
		}
		// 2: 先取消本連線這一輪的令牌, 讓 prompt 立刻以 cancelled 結束。
		var Sess = Sessions.Find(SessId);
		Sess?.TurnCts?.Cancel();
		// 3: 再通知引擎; 未知會話時引擎的 Cancel 是空操作, 故直接呼叫。
		Svc.Cancel(SessId);
	}

	private static partial Task SendErr(IAcpOut Out, JsonElement Id, i32 Code, str Msg, CT Ct) {
		// 1: 錯誤外殼由編解碼層成形, 這裡只是轉發。
		return Out.SendLine(AcpCodec.MkErr(Id, Code, Msg), Ct);
	}

	private partial async Task Drain(IAcpOut Out, CancellationTokenSource InflightCts, CT Ct) {
		// 1: 取消所有會話在跑的輪; 客戶端斷線後留著跑沒有意義。
		foreach (var Sess in Sessions.Snapshot()) {
			Sess.TurnCts?.Cancel();
			Svc.Cancel(Sess.SessId);
		}

		// 2: 取消在飛請求的令牌。只取消輪不夠: 卡在等待或 IO 上的請求也得結束,
		//    否則它們會在流關閉之後才醒來, 往已關閉的流寫。
		InflightCts.Cancel();

		// 3: 等在飛的請求收尾; 有上限, 引擎不理會取消時也不能把行程卡死。
		Task[] Pending;
		lock (_InflightLock) {
			Pending = [.. _Inflight];
		}
		if (Pending.Length == 0) {
			Out.Close();
			return;
		}
		var All = Task.WhenAll(Pending);
		var Finished = await Task.WhenAny(
			All
			, Task.Delay(Cfg.DrainTimeoutMs, CancellationToken.None)
		).ConfigureAwait(false);
		if (!ReferenceEquals(Finished, All)) {
			// 4: 逾時: 先把出口關掉, 之後任何寫入都會被丟棄, 不再碰已關閉的流。
			Out.Close();
			AppLog.Warn($"{nameof(AcpServer)}: stopped waiting for in-flight requests after the drain timeout.");
		}
		// 5: 觀察例外, 免得變成未處理的任務例外。
		try {
			await All.ConfigureAwait(false);
		} catch (Exception Ex) {
			AppLog.Warn($"{nameof(AcpServer)}: an in-flight request ended with an error during shutdown: {Ex.Message}");
		}
		// 6: 不論逾時與否, 收尾結束就關閉出口。
		Out.Close();
	}

	[Doc("""
	成形錯誤回應的 data: 帶上是哪個方法不支援。

	*為何要帶*: 客戶端可能同時試好幾個方法, 有 method 欄位才對得上。

	#Prm[Method][方法名]
	#Rtn[data 物件 JSON]
	""")]
	private static partial str MkErrData(str Method) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.Method, Method);
			W.WriteEndObject();
		});
	}
}
