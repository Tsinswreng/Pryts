namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
會話生命週期與提示的方法: `session/new|list|resume|close|set_config_option|prompt`。

*共同約定*: 會話 id 一律先查本連線的登記簿; 查不到就是 -32002,
因為「本連線沒有這個會話」與「這個會話不存在」對客戶端是同一個結果。
""")]
public partial class AcpMethodHandlers {
	private partial async Task<AcpMethodRtn> HandleSessionNew(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);
		// 1: 工作目錄必填且必須是絕對路徑。
		if (!TryCwd(P, out var Cwd)) {
			return AcpMethodRtn.BadParams("\"cwd\" must be an absolute path.");
		}
		// 2: 本輪不支援的會話擴充參數一律明確拒絕。
		if (ChkUnsupportedExtras(P) is { } Bad) {
			return Bad;
		}

		// 3: 交給引擎建會話; 模型先用引擎預設, 之後由 set_config_option 覆蓋。
		var Meta = await Svc.CreateSess(Cwd, null, Ct).ConfigureAwait(false);
		var Sess = new AcpSession {
			SessId = Meta.Id,
			Cwd = Meta.Cwd.Length > 0 ? Meta.Cwd : Cwd,
			Title = Meta.Title,
			// 會話沒有自己的模型時, 公布宿主配置的默認模型; 客戶端才不會看到空下拉。
			Model = Meta.Model ?? Cfg.DefaultModel,
		};
		Sessions.Add(Sess);

		// 4: 回應帶上完整配置選項, 客戶端才有東西可以顯示與切換。
		var Result = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionId, Sess.SessId);
			W.WritePropertyName(AcpWire.ConfigOptions);
			AcpJson.WriteRaw(W, MkConfigOptionsJson(Sess));
			W.WriteEndObject();
		});
		return AcpMethodRtn.Ok(Result);
	}

	private partial async Task<AcpMethodRtn> HandleSessionList(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);

		// 1: 可選的 cwd 過濾與分頁游標; 游標是本端自訂的不透明字串(整數偏移的字串形式)。
		str? CwdFilter = P.TryStr(AcpWire.Cwd, out var Cwd) && Cwd.Length > 0 ? NormPath(Cwd) : null;
		i64 Offset = 0;
		if (P.Has(AcpWire.Cursor)) {
			if (!P.TryI64(AcpWire.Cursor, out Offset) || Offset < 0) {
				return AcpMethodRtn.BadParams("\"cursor\" must be a non-negative integer offset.");
			}
		}

		// 2: 取全部會話; 持久化層已按最近活動倒序。
		var All = await Store.List(Ct).ConfigureAwait(false);
		var Filtered = new List<SessMeta>();
		foreach (var Meta in All) {
			if (CwdFilter is not null && NormPath(Meta.Cwd) != CwdFilter) {
				continue;
			}
			Filtered.Add(Meta);
		}

		// 3: 切一頁; 頁大小由設定給, 設定不合理時用預設值, 不讓一次清單把客戶端灌爆。
		var PageSize = Cfg.ListPageSize > 0 ? Cfg.ListPageSize : AcpServerCfg.DefaultListPageSize;
		var Page = new List<SessMeta>();
		for (var I = (i32)Math.Min(Offset, Filtered.Count); I < Filtered.Count && Page.Count < PageSize; I++) {
			Page.Add(Filtered[I]);
		}

		// 4: 成形回應; updatedAt 只在確實有時刻時出現。
		var Result = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteStartArray(AcpWire.Sessions);
			foreach (var Meta in Page) {
				W.WriteStartObject();
				W.WriteString(AcpWire.SessionId, Meta.Id);
				W.WriteString(AcpWire.Cwd, Meta.Cwd);
				if (Meta.Title.Length > 0) {
					W.WriteString(AcpWire.Title, Meta.Title);
				}
				if (AcpStamp.Iso8601(Meta.UpdatedAt) is { } UpdatedAt) {
					W.WriteString(AcpWire.UpdatedAt, UpdatedAt);
				}
				W.WriteEndObject();
			}
			W.WriteEndArray();
			// 5: 還有下一頁才給游標; 協議說「沒有 nextCursor 就是沒有更多」。
			var Next = Offset + Page.Count;
			if (Next < Filtered.Count) {
				W.WriteString(AcpWire.NextCursor, Next.ToString(System.Globalization.CultureInfo.InvariantCulture));
			}
			W.WriteEndObject();
		});
		return AcpMethodRtn.Ok(Result);
	}

	private partial async Task<AcpMethodRtn> HandleSessionResume(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);
		// 1: 會話 id 與 cwd 都是協議要求的必填欄位。
		if (!P.TryStr(AcpWire.SessionId, out var SessId) || SessId.Length == 0) {
			return AcpMethodRtn.BadParams("\"sessionId\" must be a non-empty string.");
		}
		if (!TryCwd(P, out var Cwd)) {
			return AcpMethodRtn.BadParams("\"cwd\" must be an absolute path.");
		}
		if (ChkUnsupportedExtras(P) is { } Bad) {
			return Bad;
		}

		// 2: 必須真的存在於持久化層; 本端不憑空恢復一個沒有的會話。
		var Meta = await Store.Get(SessId, Ct).ConfigureAwait(false);
		if (Meta is null) {
			return AcpMethodRtn.Err(AcpErrCode.ResourceNotFound, $"Session \"{SessId}\" was not found.");
		}
		// 3: cwd 必須與持久化的那個一致; 工作目錄不同就不是同一個會話。
		if (Meta.Cwd.Length > 0 && NormPath(Meta.Cwd) != NormPath(Cwd)) {
			return AcpMethodRtn.BadParams(
				"\"cwd\" does not match the working directory stored with this session."
			);
		}

		// 4: 登記到本連線(已存在則刷新中繼資料), 不回放舊更新。
		var Sess = new AcpSession {
			SessId = Meta.Id,
			Cwd = Meta.Cwd.Length > 0 ? Meta.Cwd : Cwd,
			Title = Meta.Title,
			Model = Meta.Model ?? Cfg.DefaultModel,
		};
		Sessions.Add(Sess);

		// 5: 回應與 session/new 同形, 差別是不帶 sessionId(協議如此定義)。
		var Result = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WritePropertyName(AcpWire.ConfigOptions);
			AcpJson.WriteRaw(W, MkConfigOptionsJson(Sess));
			W.WriteEndObject();
		});
		return AcpMethodRtn.Ok(Result);
	}

	private partial Task<AcpMethodRtn> HandleSessionClose(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);
		if (!P.TryStr(AcpWire.SessionId, out var SessId) || SessId.Length == 0) {
			return Task.FromResult(AcpMethodRtn.BadParams("\"sessionId\" must be a non-empty string."));
		}

		// 1: 從本連線移除; 移除不到就是 -32002, 不假裝關過。
		var Sess = Sessions.Remove(SessId);
		if (Sess is null) {
			return Task.FromResult(AcpMethodRtn.Err(
				AcpErrCode.ResourceNotFound
				, $"Session \"{SessId}\" is not held by this connection."
			));
		}

		// 2: 先取消在跑的一輪, 再通知引擎停; 持久化的日誌不動,
		//    所以之後仍能 list／resume 這個會話。
		Sess.TurnCts?.Cancel();
		Svc.Cancel(SessId);
		return Task.FromResult(AcpMethodRtn.Ok());
	}

	private partial async Task<AcpMethodRtn> HandleSessionDelete(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);
		if (!P.TryStr(AcpWire.SessionId, out var SessId) || SessId.Length == 0) {
			return AcpMethodRtn.BadParams("\"sessionId\" must be a non-empty string.");
		}

		// 1: 先確認它真的存在; 不存在就是 -32002, 不假裝刪過。
		var Meta = await Store.Get(SessId, Ct).ConfigureAwait(false);
		if (Meta is null) {
			return AcpMethodRtn.Err(AcpErrCode.ResourceNotFound, $"Session \"{SessId}\" was not found.");
		}

		// 2: 若本連線正持有它, 先取消在跑的一輪, 再「等它真的收完尾」。
		//    只取消是不夠的: 引擎的收尾(TurnEnd 事件)可能在刪檔之後才寫,
		//    那會把剛刪掉的會話目錄重建, 留下沒有 meta 的殘目錄。
		var Held = Sessions.Find(SessId);
		if (Held is not null) {
			Held.TurnCts?.Cancel();
			Svc.Cancel(SessId);
			var Done = Held.TurnDone;
			if (Done is not null) {
				try {
					await Done.Task
						.WaitAsync(TimeSpan.FromMilliseconds(Cfg.DeleteWaitMs), Ct)
						.ConfigureAwait(false);
				}
				catch (TimeoutException) {
					// 3: 逾時就拒絕刪除: 不硬刪, 讓呼叫方稍後重試或先處理那一輪。
					return AcpMethodRtn.Err(
						AcpErrCode.InternalError
						, $"Session \"{SessId}\" is still running; it was not deleted. "
						+ "Wait for the current turn to finish, then retry."
					);
				}
			}
			// 4: 收尾完成後才釋放所有權; 若期間又開了一輪, TryRemoveIdle 會拒絕,
			//    不能把一個重新忙碌起來的會話從登記簿清掉。
			if (!Sessions.TryRemoveIdle(SessId, out _, out var Busy) && Busy) {
				return AcpMethodRtn.Err(
					AcpErrCode.InternalError
					, $"Session \"{SessId}\" started a new turn; it was not deleted."
				);
			}
		}

		// 5: 刪持久化層。檔案被佔用或權限不足時存儲層會拋, 由伺服器轉成 -32603。
		await Store.Delete(SessId, Ct).ConfigureAwait(false);
		return AcpMethodRtn.Ok();
	}

	private partial Task<AcpMethodRtn> HandleSessionSetConfigOption(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);
		if (!P.TryStr(AcpWire.SessionId, out var SessId) || SessId.Length == 0) {
			return Task.FromResult(AcpMethodRtn.BadParams("\"sessionId\" must be a non-empty string."));
		}
		if (!P.TryStr(AcpWire.ConfigId, out var ConfigId) || ConfigId.Length == 0) {
			return Task.FromResult(AcpMethodRtn.BadParams("\"configId\" must be a non-empty string."));
		}

		var Sess = Sessions.Find(SessId);
		if (Sess is null) {
			return Task.FromResult(AcpMethodRtn.Err(
				AcpErrCode.ResourceNotFound
				, $"Session \"{SessId}\" is not held by this connection."
			));
		}

		// 1: 本端只公布 model; 其他 id 一律明確拒絕, 不靜默接受。
		if (ConfigId != AcpWire.ConfigModelId) {
			return Task.FromResult(AcpMethodRtn.BadParams(
				$"Unknown config option \"{ConfigId}\"; this agent publishes only \"{AcpWire.ConfigModelId}\"."
			));
		}
		// 2: model 是 select, 客戶端若用 boolean 形式送來就是搞錯了。
		if (P.TryStr(AcpWire.ContentType, out var ValueType) && ValueType == "boolean") {
			return Task.FromResult(AcpMethodRtn.BadParams(
				$"Config option \"{AcpWire.ConfigModelId}\" is a select, not a boolean."
			));
		}
		if (!P.TryStr(AcpWire.Value, out var Value) || Value.Length == 0) {
			return Task.FromResult(AcpMethodRtn.BadParams("\"value\" must be a non-empty model name."));
		}

		// 3: 記在連線期狀態上; 下一輪 prompt 會把它帶進 PromptReq.Model,
		//    引擎目前沒有「改會話模型」的介面, 故這是唯一能生效的接法。
		Sess.Model = Value;

		var Result = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WritePropertyName(AcpWire.ConfigOptions);
			AcpJson.WriteRaw(W, MkConfigOptionsJson(Sess));
			W.WriteEndObject();
		});
		return Task.FromResult(AcpMethodRtn.Ok(Result));
	}

	private partial async Task<AcpMethodRtn> HandleSessionPrompt(AcpCall Call, CT Ct) {
		var P = new AcpParams(Call.Params);
		if (!P.TryStr(AcpWire.SessionId, out var SessId) || SessId.Length == 0) {
			return AcpMethodRtn.BadParams("\"sessionId\" must be a non-empty string.");
		}
		var Sess = Sessions.Find(SessId);
		if (Sess is null) {
			return AcpMethodRtn.Err(AcpErrCode.ResourceNotFound, $"Session \"{SessId}\" was not found.");
		}

		// 1: 解析內容塊; 缺 prompt 或含不支援的塊都回 -32602。
		JsonElement? PromptEl = P.TryArr(AcpWire.Prompt, out var Arr) ? Arr : null;
		var Content = AcpPromptContent.Parse(PromptEl);
		if (Content.IsErr) {
			return AcpMethodRtn.BadParams(Content.ErrMsg!);
		}
		if (Content.Text.Length == 0 && Content.Images.Count == 0) {
			return AcpMethodRtn.BadParams(AcpTexts.EmptyPrompt);
		}

		// 2: 佔住本會話的單輪名額; 已有在跑的一輪就明確拒絕, 不排隊也不偷偷合併。
		var TurnCts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		if (!Sessions.TryBeginTurn(SessId, TurnCts)) {
			TurnCts.Dispose();
			return AcpMethodRtn.BadParams(AcpTexts.PromptBusy);
		}

		// 3: 本輪的接收端: 投影器每輪一個, 助手消息序號才不會跨輪累加。
		var Sink = new AcpSink(Call.Out, new AcpEvProjector(Cfg, SessId), SessId);
		try {
			var Req = new PromptReq {
				SessId = SessId,
				Text = Content.Text.Length > 0 ? Content.Text : null,
				Images = Content.Images.Count > 0 ? Content.Images : null,
				Model = Sess.Model,
			};
			var Stop = await Svc.Prompt(Req, Sink, TurnCts.Token).ConfigureAwait(false);
			return AcpMethodRtn.Ok(MkStopReasonJson(AcpStopReason.FromEngine(Stop)));
		} catch (OperationCanceledException) when (TurnCts.IsCancellationRequested) {
			// 4: 取消是協議上的正常結束: 回應 cancelled, 而不是錯誤。
			//    這裡吞掉例外是刻意的——協議要求取消必須以 stopReason 表達。
			return AcpMethodRtn.Ok(MkStopReasonJson(AcpStopReason.Cancelled));
		} finally {
			// 5: 無論成敗都釋放名額; 之後的 prompt 才能開始新的一輪。
			Sessions.EndTurn(SessId, TurnCts);
			TurnCts.Dispose();
		}
	}
}
