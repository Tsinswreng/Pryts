namespace Pryts.Core.Agent;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(IAgentSvc)}} 的默認實現：一輪多步的循環。

一步＝一次模型請求＋它要求的工具。一輪由 {{nameof(SvcAgent.Prompt)}} 開，做完所有欠下的工作才關。
流程照 dsh 的輪次流程：

```
TurnStart
  （開步前）MaybeCompact → 必要時追加 Compact，歷史由摘要重建
  UserMsg（含附件引用）
  每一步：
    BuildSystem + BuildHistory → ILLM.Stream
    邊收邊把正文／思考增量送到 sink（不進日誌）
    追加 AssistantMsg（完整正文）→ 追加 Usage
    對每個 ToolCall：追加 ToolCall → 執行 → 追加 ToolResult
    有工具調用就進下一步；沒有就結束
TurnEnd（停止原因）
```

*為何先壓縮再寫用戶訊息*: 壓縮的語義是「摘要取代它之前的全部歷史」。若先把本輪用戶訊息
寫進日誌再壓，那條訊息會被算進被取代的範圍，模型下一步就看不到用戶剛說的話。

*為何工具結果必須全部回填*: 供應商要求每個 tool_call 都有對應的 tool 結果，缺一條就讓
下一輪請求直接失敗。故取消或出錯時，未完成的調用會補一條失敗結果，而不是留著空洞。

*重入*: 同一會話同時只跑一輪；第二次 {{nameof(SvcAgent.Prompt)}} 直接拒絕（拋），不排隊。

*取消*: {{nameof(SvcAgent.Cancel)}} 觸發本輪的 CTS；串流與工具的令牌同時失效。
已生成的正文留在 Err 事件裡，但不進模型歷史（投影略過 Err）。
""")]
public class SvcAgent : IAgentSvc {
	[Doc("會話事件來源；所有狀態都由它讀出與追加。")]
	public ISessionStore Store { get; set; }

	[Doc("系統提示與歷史的組裝者。")]
	public IPromptBuilder PromptBuilder { get; set; }

	[Doc("上下文壓縮器；每輪開步前問一次要不要壓。")]
	public ICompactor Compactor { get; set; }

	[Doc("模型接入。")]
	public ILLM Llm { get; set; }

	[Doc("工具註冊表；按名查找並提供給模型的工具聲明。")]
	public IToolRegistry Tools { get; set; }

	[Doc("權限門面；工具執行時看到的是當下的模式。")]
	public ISvcPerm Perm { get; set; }

	[Doc("引擎配置來源；步數上限與默認模型從這裡取。")]
	public IAgentCfgSrc Cfg { get; set; }

	[Doc("""
	會話事件的進程內廣播；Follow 用它接上「訂閱之後」發生的事件。
	默認自建一個，宿主想跨服務共用時可以換掉。
	""")]
	public SessEvFollowHub Hub { get; set; } = new();

	[Doc($$"""
	同一回覆內多個工具的並行上限。

	*為何是常量*: AgentCfg 目前沒有這個鍵（契約只有 MaxSteps／CompactThreshold／PermMode／Model）。
	先固定在引擎裡，等配置鍵加上來時只改這一個屬性，呼叫方不必動。
	""")]
	public static i32 MaxToolParallel => 4;

	[Doc("正在跑的輪次：會話 id → 該輪的取消源。用併發字典是為了讓重入判斷是原子的。")]
	readonly ConcurrentDictionary<str, CancellationTokenSource> _Running = new();

	[Doc("建構子；七個依賴都不可為 null，缺一個都會讓某一類事件無處落地。")]
	public SvcAgent(
		ISessionStore Store,
		IPromptBuilder PromptBuilder,
		ICompactor Compactor,
		ILLM Llm,
		IToolRegistry Tools,
		ISvcPerm Perm,
		IAgentCfgSrc Cfg
	) {
		this.Store = Store;
		this.PromptBuilder = PromptBuilder;
		this.Compactor = Compactor;
		this.Llm = Llm;
		this.Tools = Tools;
		this.Perm = Perm;
		this.Cfg = Cfg;
	}

	public async Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		var Meta = new SessMeta {
			// Cwd 給 null 時用進程的當前目錄：這是引擎唯一碰「進程狀態」的地方，
			// 因為會話建立時還沒有任何宿主上下文可問。
			Cwd = str.IsNullOrWhiteSpace(Cwd) ? Environment.CurrentDirectory : Path.GetFullPath(Cwd),
			Model = str.IsNullOrWhiteSpace(Model) ? null : Model,
			Title = "",
		};
		// id 與時間戳由存儲層補；標題留空，等第一條用戶訊息或界面再決定。
		return await Store.Create(Meta, Ct);
	}

	public async Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		// 1: 前置校驗。這些錯誤是呼叫方用錯，直接拋，不寫進會話日誌。
		if (str.IsNullOrWhiteSpace(Req.SessId)) {
			throw new ArgumentException(Todo.I18n("會話 id 不能為空。"), nameof(Req));
		}
		if (str.IsNullOrWhiteSpace(Req.Text) && (Req.Images is null || Req.Images.Count == 0)) {
			throw new ArgumentException(Todo.I18n("提示至少要有一個文字或一張圖片。"), nameof(Req));
		}
		var SessId = Req.SessId;
		var Meta = await Store.Get(SessId, Ct)
			?? throw new ArgumentException(Todo.I18n("會話不存在。"), nameof(Req));

		// 2: 佔位。TryAdd 是原子的，兩個並發 Prompt 只會有一個成功。
		var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		if (!_Running.TryAdd(SessId, Cts)) {
			Cts.Dispose();
			throw new InvalidOperationException(Todo.I18n("此會話已有一輪正在進行，請先取消或等它結束。"));
		}

		var CTurn = Cts.Token;
		var MaxSteps = Cfg.Cur.MaxSteps;
		var StopReason = SvcStopReason.EndTurn;
		AssistantAcc? CurAcc = null;
		IList<ToolCall>? CurCalls = null;
		ToolOut?[]? CurOuts = null;
		// 已經寫進日誌的 ToolCall 數量：取消發生在寫調用與回填結果之間時，
		// 只能補「已經公告過」的那些結果，否則會出現沒有對應調用的孤立 ToolResult。
		var CurAnnounced = 0;
		// 已經寫進日誌的 ToolResult 下標；收尾補齊時要跳過它們，避免重複回填。
		bool[]? CurDone = null;

		try {
			await EmitEv(SessId, Sink, SessEvMk.TurnStart(), CTurn);

			// 3: 開步前壓縮。Compact 事件一旦追加，投影就以摘要為起點，
			//    故本輪的用戶訊息要排在它之後才不會被摘要吞掉。
			//    壓縮是優化而不是前置條件：它自己失敗時記一條警告繼續走，
			//    不能因為「摘要生成不出來」就讓整輪開不起來；取消例外照樣往外拋。
			var Compacted = false;
			try {
				Compacted = await Compactor.MaybeCompact(SessId, CTurn);
			}
			catch (OperationCanceledException) {
				throw;
			}
			catch (Exception Ex) {
				AppLog.Warn($"會話 '{SessId}' 的上下文壓縮失敗，本輪繼續：{Ex.Message}");
			}
			if (Compacted) {
				await EmitCompactedEvent(SessId, Sink, CTurn);
			}

			// 4: 附件先落盤，事件只記引用（順序照存儲層契約：先 AppendAttachments 再寫 UserMsg）。
			IList<AttachmentRef>? Refs = null;
			if (Req.Images is { Count: > 0 }) {
				Refs = await Store.AppendAttachments(SessId, Req.Images, CTurn);
			}
			var UserEv = SessEvMk.UserMsg(Req.Text);
			UserEv.Attachments = Refs;
			await EmitEv(SessId, Sink, UserEv, CTurn);

			// 5: 主循環。每一步重組提示：時間會變、歷史剛長了一截、配置可能被改。
			var Steps = 0;
			while (true) {
				if (Steps >= MaxSteps) {
					StopReason = SvcStopReason.MaxSteps;
					break;
				}
				Steps++;

				var Model = ResolveModel(Req.Model, Meta);
				var ReqLlm = await MkLlmReq(SessId, Meta.Cwd, Model, CTurn);
				CurAcc = new AssistantAcc();
				CurCalls = null;
				CurOuts = null;

				await EmitDelta(Sink, new AgentDelta {
					SessId = SessId,
					Kind = EAgentDeltaKind.AssistantStart,
				}, CTurn);
				try {
					await foreach (var Chunk in Llm.Stream(ReqLlm, CTurn)) {
						CTurn.ThrowIfCancellationRequested();
						if (Chunk.Kind == ELlmChunk.Error) {
							// 供應商的失敗以片段回報；轉成例外統一走本輪的錯誤路徑。
							throw new InvalidOperationException(
								Todo.I18n("模型串流失敗：") + (Chunk.ErrMsg ?? "")
							);
						}
						CurAcc.Accept(Chunk);
						// 文字／思考增量邊收邊發：界面要即時看到，日誌只留最終版本。
						if (Chunk.Kind == ELlmChunk.Text && Chunk.Text is not null) {
							await EmitDelta(Sink, new AgentDelta {
								SessId = SessId,
								Kind = EAgentDeltaKind.Text,
								Text = Chunk.Text,
							}, CTurn);
						}
						else if (Chunk.Kind == ELlmChunk.Thinking && Chunk.Text is not null) {
							await EmitDelta(Sink, new AgentDelta {
								SessId = SessId,
								Kind = EAgentDeltaKind.Thinking,
								Text = Chunk.Text,
							}, CTurn);
						}
						if (Chunk.Kind == ELlmChunk.Done) {
							break;
						}
					}
				}
				finally {
					await EmitDelta(Sink, new AgentDelta {
						SessId = SessId,
						Kind = EAgentDeltaKind.AssistantEnd,
					}, CTurn);
				}

				// 6: 提交本步。模型回覆必須完整進日誌，即使正文為空而只有工具調用。
				//    完全空白的回覆（沒有正文、思考、工具調用）不提交：供應商一般不接受
				//    內容為空的 assistant 訊息，寫進歷史只會讓下一輪請求被拒。
				var HasCalls = CurAcc.ToolCallMap.Count > 0;
				var HasAnyContent = !str.IsNullOrEmpty(CurAcc.Text) || CurAcc.Thinking is not null || HasCalls;
				if (HasAnyContent) {
					await EmitEv(
						SessId, Sink,
						SessEvMk.AssistantMsg(CurAcc.Text, CurAcc.Thinking, Model),
						CTurn
					);
				}
				if (CurAcc.HasUsage) {
					await EmitEv(
						SessId, Sink,
						SessEvMk.UsageEv(Model, CurAcc.InTokens, CurAcc.OutTokens, CurAcc.CacheHitTokens),
						CTurn
					);
				}

				var Calls = CurAcc.Calls();
				if (Calls.Count == 0) {
					// 沒有工具調用就是本輪自然結束；供應商的停止原因只影響記錄用語。
					StopReason = SvcStopReason.MapFromProvider(CurAcc.ProviderStopReason);
					break;
				}

				// 7: 工具步驟。先把調用全部寫進日誌，再並行執行，最後按調用順序回填結果；
				//    這樣即使執行到一半取消，日誌裡也看得出「哪些調用已經開始」。
				CurCalls = Calls;
				CurOuts = new ToolOut?[Calls.Count];
				CurDone = new bool[Calls.Count];
				CurAnnounced = 0;
				foreach (var Call in Calls) {
					await EmitEv(SessId, Sink, SessEvMk.ToolCallEv(Call), CTurn);
					CurAnnounced++;
				}
				await RunTools(SessId, Meta.Cwd, Calls, CurOuts, CTurn);
				for (var i = 0; i < Calls.Count; i++) {
					// RunTools 保證每個位置都有結果（工具拋例外也轉成失敗結果）。
					await EmitEv(SessId, Sink, SessEvMk.ToolResultEv(Calls[i], CurOuts[i]!), CTurn);
					CurDone[i] = true;
				}
				CurCalls = null;
				CurOuts = null;
				CurDone = null;
				CurAnnounced = 0;
				// 有工具就進下一步，由上層 while 決定要不要再來一次。
			}
		}
		catch (OperationCanceledException) {
			// 取消：已生成的正文留日誌但不進模型歷史，停止原因記 cancelled。
			StopReason = SvcStopReason.Cancelled;
			await TryAppendCancel(SessId, Sink, CurAcc);
		}
		catch (Exception Ex) {
			StopReason = SvcStopReason.Error;
			AppLog.Error(Ex, $"會話 '{SessId}' 的這一輪失敗。");
			// 錯誤事件用 CT.None：本輪的令牌很可能已經失效，但錯誤本身必須寫得進去。
			await TryAppend(Store, Hub, SessId, SessEvMk.ErrEv(Ex.Message, CurAcc?.Text), Sink);
		}
		finally {
			// 8: 補齊缺失的工具結果。取消或出錯時可能只寫了 ToolCall 而沒有結果，
			//    留著空洞會讓下一次請求直接不合協議；補一條失敗結果是最小修復。
			await TryFillMissingToolResults(SessId, Sink, CurCalls, CurOuts, CurDone, CurAnnounced);
			// 9: TurnEnd 一定落盤（用 CT.None）；沒有它，恢復時就看不出這一輪是結束了還是崩了。
			await TryAppend(Store, Hub, SessId, SessEvMk.TurnEnd(StopReason), Sink);
			_Running.TryRemove(SessId, out _);
			Cts.Dispose();
		}
		return StopReason;
	}

	public void Cancel(str SessId) {
		// 沒有進行中的輪就是空操作：界面可能連按兩下停止，不該因此報錯。
		if (_Running.TryGetValue(SessId, out var Cts)) {
			try {
				Cts.Cancel();
			}
			catch (ObjectDisposedException) {
				// 這一輪剛好在收尾：取消源已釋放，等於沒有可取消的輪次。
			}
		}
	}

	public async IAsyncEnumerable<SessEv> Follow(
		str SessId,
		[EnumeratorCancellation] CT Ct
	) {
		// 1: 先訂閱再回放，才不會漏掉「回放與訂閱之間」追加的事件。
		var Reader = Hub.Subscribe(SessId, out var Ch);
		var Seen = new HashSet<str>();
		try {
			await foreach (var Ev in Store.Read(SessId, Ct)) {
				Seen.Add(Ev.Id);
				yield return Ev;
			}

			// 2: 回放之後接上實時事件；重複的（回放時已見過）略過。
			while (true) {
				SessEv Ev;
				try {
					Ev = await Reader.ReadAsync(Ct);
				}
				catch (ChannelClosedException) {
					yield break;
				}
				if (!Seen.Add(Ev.Id)) {
					continue;
				}
				yield return Ev;
			}
		}
		finally {
			Hub.Unsubscribe(SessId, Ch);
		}
	}

	[Doc("決定本次請求用的模型；會話級設定優先於全局默認，單輪覆蓋又在兩者之上。")]
	str ResolveModel(str? Override, SessMeta Meta) {
		var Model = Override ?? Meta.Model ?? Cfg.Cur.Model;
		if (str.IsNullOrWhiteSpace(Model)) {
			throw new InvalidOperationException(Todo.I18n("沒有可用的模型：請在會話或配置裡指定。"));
		}
		return Model;
	}

	[Doc("組裝送給模型的一次請求：系統提示在最前，歷史在後，工具聲明在頂層。")]
	async Task<LlmReq> MkLlmReq(str SessId, str Cwd, str Model, CT Ct) {
		var Sys = await PromptBuilder.BuildSystem(SessId, Cwd, Ct);
		var Hist = await PromptBuilder.BuildHistory(SessId, Ct);
		var Msgs = new List<LlmMsg>(Hist.Count + 1) {
			new LlmMsg { Role = EMsgRole.System, Text = Sys },
		};
		Msgs.AddRange(Hist);
		return new LlmReq {
			Model = Model,
			Msgs = Msgs,
			Tools = Tools.All.Select(x => x.Def).ToList(),
		};
	}

	[Doc("""
	並行執行一批工具調用，把結果寫進 Outs 的對應位置。
	*為何結果用陣列而不是回傳清單*: 並行完成順序與調用順序無關，日誌要按調用順序寫，
	故用索引定位，再由呼叫方按順序回填。
	""")]
	async Task RunTools(
		str SessId, str Cwd, IList<ToolCall> Calls, ToolOut?[] Outs, CT Ct
	) {
		// 權限模式在開跑前取一次：整批工具看到同一種模式，語義上比較好解釋。
		var Ctx = new SvcToolCtx {
			SessId = SessId,
			Cwd = Cwd,
			Perm = Perm.Cur,
		};
		using var Gate = new SemaphoreSlim(MaxToolParallel, MaxToolParallel);
		var Tasks = new List<Task>(Calls.Count);
		for (var i = 0; i < Calls.Count; i++) {
			var Idx = i;
			Tasks.Add(RunOneGated(Idx));
		}
		await Task.WhenAll(Tasks);

		async Task RunOneGated(i32 Idx) {
			await Gate.WaitAsync(Ct);
			try {
				Outs[Idx] = await RunOne(Calls[Idx], Ctx, Ct);
			}
			finally {
				Gate.Release();
			}
		}
	}

	[Doc("""
	執行單個工具。
	*失敗不拋*: 可預期失敗（找不到工具、工具內部報錯）一律包成 ToolOut 回填，
	只有取消才往外拋，讓本輪停下來。
	""")]
	async Task<ToolOut> RunOne(ToolCall Call, IToolCtx Ctx, CT Ct) {
		var Tool = Tools.Find(Call.Name);
		if (Tool is null) {
			// 模型可能調用一個不存在或已被移除的工具；回填明確訊息讓它改調別的工具。
			return new ToolOut {
				Content = $"找不到名為「{Call.Name}」的工具。請依【工具清單】改用可用的工具。",
				IsError = true,
			};
		}
		try {
			return await Tool.Run(Call, Ctx, Ct);
		}
		catch (OperationCanceledException) {
			throw;
		}
		catch (Exception Ex) {
			// 工具契約說「只有程式缺陷才拋」；真的拋了也不能讓整輪陪葬，
			// 記一條錯誤日誌並把失敗回填，模型還有機會換做法。
			AppLog.Error(Ex, $"工具 '{Call.Name}' 執行時拋出例外。");
			return new ToolOut {
				Content = "工具執行失敗：" + Ex.Message,
				IsError = true,
			};
		}
	}

	[Doc("""
	補齊沒有結果的工具調用。
	*為何用 CT.None*: 走到這裡通常是取消或錯誤，本輪令牌已失效，但結果仍必須落盤。
	""")]
	async Task TryFillMissingToolResults(
		str SessId,
		IAgentEvSink? Sink,
		IList<ToolCall>? Calls,
		ToolOut?[]? Outs,
		bool[]? Done,
		i32 Announced
	) {
		if (Calls is null || Outs is null || Done is null) {
			return;
		}
		// 只補已經公告過的調用：連 ToolCall 事件都沒寫進去的那些，補了反而是孤立的 Tool 訊息。
		var Count = Math.Min(Announced, Calls.Count);
		for (var i = 0; i < Count; i++) {
			if (Done[i]) {
				continue;
			}
			var Out = Outs[i] ?? new ToolOut {
				Content = "工具未執行完：本輪已中止。",
				IsError = true,
			};
			await TryAppend(Store, Hub, SessId, SessEvMk.ToolResultEv(Calls[i], Out), Sink);
		}
	}

	[Doc("""
	追加一條事件並轉發；追加失敗不拋，避免一本壞掉的日誌把整輪的收尾也拖垮。
	*為何要廣播*: 收尾事件(TurnEnd／Err／補齊的工具結果)走的是這條路，
	跟隨端若只從 EmitEv 收到廣播，就會永遠等不到「這一輪結束了」。
	""")]
	static async Task TryAppend(ISessionStore Store, SessEvFollowHub Hub, str SessId, SessEv Ev, IAgentEvSink? Sink) {
		try {
			await Store.Append(SessId, Ev, CancellationToken.None);
		}
		catch (Exception Ex) {
			AppLog.Error(Ex, $"會話 '{SessId}' 的事件寫入失敗（{Ev.Type}）。");
			return;
		}
		Hub.Publish(SessId, Ev);
		await Notify(Sink, Ev, CancellationToken.None);
	}

	[Doc("追加取消事件：只有確實生成過正文時才留 Err，避免為一個空輪次寫錯誤。")]
	async Task TryAppendCancel(str SessId, IAgentEvSink? Sink, AssistantAcc? Acc) {
		var Partial = Acc?.Text;
		if (str.IsNullOrEmpty(Partial)) {
			return;
		}
		await TryAppend(Store, Hub, SessId, SessEvMk.ErrEv(Todo.I18n("本輪已取消。"), Partial), Sink);
	}

	[Doc("""
	把壓縮器剛追加的 Compact 事件也送給接收端。
	*為何要回讀*: ICompactor 只回 bool，壓縮器又沒有接收端；事件已落盤，
	回讀最後一條即可拿到摘要正文。這只在真的壓縮時發生，代價可接受。
	""")]
	async Task EmitCompactedEvent(str SessId, IAgentEvSink? Sink, CT Ct) {
		SessEv? Last = null;
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			Last = Ev;
		}
		if (Last is null || Last.Type != ESessEvType.Compact) {
			return;
		}
		Hub.Publish(SessId, Last);
		await Notify(Sink, Last, Ct);
	}

	[Doc("追加事件、廣播、再交給接收端；三步的順序就是界面看到的順序。")]
	async Task EmitEv(str SessId, IAgentEvSink? Sink, SessEv Ev, CT Ct) {
		await Store.Append(SessId, Ev, Ct);
		Hub.Publish(SessId, Ev);
		await Notify(Sink, Ev, Ct);
	}

	[Doc("通知接收端一條已提交事件；接收端出錯只記日誌，不影響模型串流。")]
	static async Task Notify(IAgentEvSink? Sink, SessEv Ev, CT Ct) {
		if (Sink is null) {
			return;
		}
		try {
			await Sink.OnEv(Ev, Ct);
		}
		catch (Exception Ex) {
			AppLog.Warn($"事件接收端在處理 {Ev.Type} 時拋出：{Ex.Message}");
		}
	}

	[Doc("通知接收端一條瞬時增量；同樣不讓接收端的錯誤反過來中斷模型串流。")]
	static async Task EmitDelta(IAgentEvSink? Sink, AgentDelta Delta, CT Ct) {
		if (Sink is null) {
			return;
		}
		try {
			await Sink.OnDelta(Delta, Ct);
		}
		catch (Exception Ex) {
			AppLog.Warn($"事件接收端在處理增量 {Delta.Kind} 時拋出：{Ex.Message}");
		}
	}
}
