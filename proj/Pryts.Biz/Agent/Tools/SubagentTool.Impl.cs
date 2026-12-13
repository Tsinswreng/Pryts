namespace Pryts.Biz.Agent.Tools;

using System.Collections.Concurrent;
using System.Text;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 SubagentTool 的函數實現，聲明見 SubagentTool.cs。
public partial class SubagentTool {
	public partial SubagentTool(ISessionStore? Store, IAgentSvc? Agent) {
		this.Store = Store;
		this.Agent = Agent;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 權限。派子會啟動模型請求與工具，只讀模式必須拒絕。
		if (Ctx.Perm == Pryts.Core.Agent.EPermMode.ReadOnly) {
			return ToolOuts.Err(
				"Permission denied: the current permission mode is ReadOnly. "
				+ "Spawning subagents requires Full mode."
			);
		}

		// 2: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("prompt", out var Prompt, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetOptStr("model", out var Model, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetOptStr("cwd", out var RawCwd, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (str.IsNullOrWhiteSpace(Prompt)) {
			return ToolOuts.Err("Argument `prompt` must not be empty.");
		}
		if (Store is null || Agent is null) {
			return ToolOuts.Err(
				"Session services are not available; cannot spawn a subagent. "
				+ "The host must register ISessionStore and IAgentSvc."
			);
		}

		// 3: 深度上限。沿 ParentId 鏈數祖先；當前會話已達上限就拒絕，避免無限遞歸。
		SessMeta? Parent;
		try {
			Parent = await Store.Get(Ctx.SessId, Ct);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to read the current session: {ex.Message}");
		}
		var Depth = 0;
		var Cur = Parent;
		var Guard = 0;
		while (Cur?.ParentId is { Length: > 0 } ParentId && Guard++ < 64) {
			try {
				Cur = await Store.Get(ParentId, Ct);
			} catch (Exception ex) when (ex is not OperationCanceledException) {
				return ToolOuts.Err($"Failed to walk the parent chain: {ex.Message}");
			}
			Depth++;
		}
		if (Depth >= MaxDepth) {
			return ToolOuts.Err(
				$"Subagent depth limit reached ({MaxDepth} levels). "
				+ "Finish the current task instead of delegating further."
			);
		}

		// 4: 會話級子智能體數量上限。先預留名額，再建立子會話；
		//    `await Prompt` 之前就佔住配額，否則並行調用會全部看到 running=0。
		//    0 表示不限。
		var Limit = Cfg?.Cur.SubagentMaxPerSess ?? 4;
		var ChildId = SessEvMk.NewId();
		var Reserved = false;
		if (Limit > 0) {
			var QuotaErr = await TryReserveSlot(Ctx.SessId, ChildId, Limit, Ct);
			if (QuotaErr is not null) {
				return ToolOuts.Err(QuotaErr);
			}
			Reserved = true;
		}

		try {
		// 5: 決定子會話的工作目錄與模型。顯式參數優先，否則沿用父會話。
		var ChildCwd = Parent?.Cwd ?? Ctx.Cwd;
		if (!str.IsNullOrWhiteSpace(RawCwd)) {
			if (!ToolPath.TryResolve(RawCwd, Ctx.Cwd, out var FullCwd, out var PErr)) {
				return ToolOuts.Err(PErr!);
			}
			ChildCwd = FullCwd;
		}
		if (str.IsNullOrWhiteSpace(ChildCwd) || !Directory.Exists(ChildCwd)) {
			return ToolOuts.Err($"Subagent working directory does not exist: {ChildCwd}");
		}
		var ChildModel = str.IsNullOrWhiteSpace(Model) ? Parent?.Model : Model;

		// 6: 建子會話。ParentId 直接寫進中繼資料，列表與深度計算才看得到。
		//    *代價*：這裡直連存儲，繞過了 IAgentSvc.CreateSess 的建立流程。
		//    目前契約沒有帶 ParentId 的建立入口；將來引擎若在 CreateSess 補上註冊／掛 Hub，
		//    必須改回走引擎，否則子會話會缺那些掛載。
		SessMeta Child;
		try {
			Child = await Store.Create(new SessMeta {
				Id = ChildId,
				Cwd = ChildCwd,
				Model = ChildModel,
				Title = MkTitle(Prompt),
				ParentId = Ctx.SessId,
			}, Ct);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to create the subagent session: {ex.Message}");
		}

		// 7: 發一輪提示並等它結束。取消或失敗都要順手終止子會話，避免留下孤兒進程。
		str StopReason;
		try {
			StopReason = await Agent.Prompt(new PromptReq {
				SessId = Child.Id,
				Text = Prompt,
				Model = ChildModel,
			}, null, Ct);
		} catch (OperationCanceledException) {
			Agent.Cancel(Child.Id);
			return ToolOuts.Err(
				$"Subagent `{Child.Id}` was cancelled before it finished."
			);
		} catch (Exception ex) {
			Agent.Cancel(Child.Id);
			return ToolOuts.Err($"Subagent `{Child.Id}` failed: {ex.Message}");
		}

		// 8: 從子的日誌取最後一條助手回覆。工具只回文字，不把子的整個事件流塞給父。
		str? Final = null;
		var HasAssistant = false;
		try {
			await foreach (var Ev in Store.Read(Child.Id, Ct)) {
				if (Ev.Type != ESessEvType.AssistantMsg) {
					continue;
				}
				HasAssistant = true;
				if (!str.IsNullOrEmpty(Ev.Text)) {
					Final = Ev.Text;
				}
			}
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to read the subagent log: {ex.Message}");
		}

		var Reply = Final ?? "";
		if (Reply.Length > MaxReplyChars) {
			Reply = string.Concat(
				Reply.AsSpan(0, MaxReplyChars)
				,$"\n[reply truncated at {MaxReplyChars} characters; read session {Child.Id} for the rest]"
			);
		}

		var Sb = new StringBuilder();
		Sb.Append("Subagent session: ").Append(Child.Id).Append('\n');
		Sb.Append("Stop reason: ").Append(StopReason).Append('\n');
		Sb.Append('\n');
		if (HasAssistant) {
			Sb.Append(Reply.Length == 0 ? "(empty reply)" : Reply);
		} else if (StopReason.Contains("error", StringComparison.OrdinalIgnoreCase)) {
			return ToolOuts.Err(
				$"Subagent `{Child.Id}` finished without an assistant message "
				+ $"(stop reason: {StopReason})."
			);
		} else {
			Sb.Append("(no assistant text)");
		}
		return ToolOuts.Ok(Sb.ToString());
		} finally {
			if (Reserved) {
				ReleaseSlot(Ctx.SessId, ChildId);
			}
		}
	}

	[Doc("在建立子會話前預留名額；成功回 null，失敗回可讀錯誤。")]
	private partial async Task<str?> TryReserveSlot(str SessId, str ChildId, i32 Limit, CT Ct) {
		await _QuotaGate.WaitAsync(Ct);
		try {
			IList<SessMeta> All;
			try {
				All = await Store!.List(Ct);
			} catch (Exception ex) when (ex is not OperationCanceledException) {
				return $"Failed to list sessions for the subagent limit: {ex.Message}";
			}

			var Reserved = _Reserved.GetOrAdd(SessId, _ => new ConcurrentDictionary<str, byte>(StringComparer.Ordinal));
			var Running = new List<SessMeta>();
			foreach (var Child in All) {
				if (Child.ParentId != SessId || Reserved.ContainsKey(Child.Id)) {
					continue;
				}
				try {
					var Status = await ListAgentsTool.DeriveStatus(Store!, Child.Id, Ct);
					if (string.Equals(Status, "running", StringComparison.OrdinalIgnoreCase)) {
						Running.Add(Child);
					}
				} catch (OperationCanceledException) {
					throw;
				} catch (Exception ex) {
					// 單一子會話的日誌讀不到不該讓上限判斷整批失效。
					AppLog.Warn($"Failed to derive status for child session `{Child.Id}`: {ex.Message}");
				}
			}

			var Count = Reserved.Count + Running.Count;
			if (Count >= Limit) {
				var Sb = new StringBuilder();
				Sb.Append("Subagent limit reached: ")
					.Append(Count)
					.Append('/')
					.Append(Limit)
					.AppendLine(" child session(s) reserved or running for this session.");
				foreach (var Child in Running) {
					Sb.Append("- ")
						.Append(Child.Id)
						.Append(": ")
						.Append(str.IsNullOrWhiteSpace(Child.Title) ? "(untitled)" : Child.Title)
						.AppendLine();
				}
				foreach (var Id in Reserved.Keys) {
					if (!Running.Any(One => One.Id == Id)) {
						Sb.Append("- ").Append(Id).AppendLine(": (starting)");
					}
				}
				Sb.Append("Wait for one to finish or interrupt one with `interrupt_agent` before spawning another.");
				return Sb.ToString();
			}

			// 3: 佔住名額；這一步必須在 `await Prompt` 之前完成。
			Reserved[ChildId] = 0;
			return null;
		} finally {
			_QuotaGate.Release();
		}
	}

	[Doc("釋放先前預留的名額。")]
	private partial void ReleaseSlot(str SessId, str ChildId) {
		if (!_Reserved.TryGetValue(SessId, out var Reserved)) {
			return;
		}
		Reserved.TryRemove(ChildId, out _);
		if (Reserved.IsEmpty) {
			_Reserved.TryRemove(SessId, out _);
		}
	}

	[Doc("把提示詞截成標題；只取第一行，過長就截斷。")]
	static str MkTitle(str Prompt) {
		var FirstLine = Prompt.Split('\n', 2)[0].Trim();
		return FirstLine.Length <= 80 ? FirstLine : FirstLine[..80];
	}
}
