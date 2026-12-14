namespace Pryts.Core.Agent;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Pryts.Core.Infra.Json;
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
public class SvcAgent : IAgentSvc, IDisposable {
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
	會話標題生成器；首輪正常結束後補一次標題。
	*可為 null*: 測試或無界面嵌入時不需要標題生成，關掉它才不會讓假模型的腳本被額外請求吃掉。
	""")]
	public ISvcTitleGen? TitleGen { get; set; }

	[Doc($$"""
	最近一次標題生成工作。

	*為何不對外等待*: 標題是收尾之後的錦上添花，不該讓 `Prompt` 多等一次模型請求；
	但測試與診斷需要一個把手確認它真的跑完，故留這個屬性。
	*何時清掉*: 下一次啟動標題生成時覆蓋、{{nameof(Dispose)}} 時置空。
	刻意不在任務完成時清：呼叫方可能在完成之後才來讀這個把手，
	那時回 null 會讓「確認它跑完」這件事變得靠運氣；留一個已完成任務的引用成本可忽略。
	""")]
	public Task? LastTitleTask {
		get => _LastTitleTask;
		set => _LastTitleTask = value;
	}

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

	[Doc($$"""
	呼叫方用錯時給的訊息。集中在這裡，ACP／界面才能靠同一組字串辨識失敗原因。

	*為何不引入專用例外型別*: 目前引擎與呼叫方都以 {{nameof(ArgumentException)}} 表達「你給的參數不對」，
	ACP 端把它映射成 -32602。若要精確區分「會話不存在」為 -32002，需要一個專用型別；
	本輪沒有引入（會動到 Core 的例外契約），故先在這裡統一訊息並在 {{nameof(Prompt)}}／{{nameof(Fork)}} 的註釋說明限制。
	""")]
	public static str MsgSessNotFound => Todo.I18n("會話不存在。");

	[Doc("會話 id 為空時給的訊息。")]
	public static str MsgEmptySessId => Todo.I18n("會話 id 不能為空。");

	[Doc("提示既沒有文字也沒有圖片時給的訊息。")]
	public static str MsgEmptyPrompt => Todo.I18n("提示至少要有一個文字或一張圖片。");

	[Doc("Fork 指定的截止事件不存在時給的訊息。")]
	public static str MsgEvNotFound => Todo.I18n("找不到指定的事件，無法分叉。");

	[Doc("同一會話已有進行中的一輪時給的訊息。")]
	public static str MsgTurnBusy => Todo.I18n("此會話已有一輪正在進行，請先取消或等它結束。");

	[Doc($$"""
	取消後等這一輪收尾的上限。

	*為何要有上限*: 取消只是請求; 工具不理會取消時, 等待者不能無限等下去。
	默認 30 秒足夠讓正常的一輪收尾, 又不會讓界面永遠停在「停止中」。
	測試或嵌入端可調小。
	""")]
	public TimeSpan TurnWaitTimeout { get; set; } = TimeSpan.FromSeconds(30);

	[Doc("等這一輪收尾逾時時給的訊息; 界面可直接顯示。")]
	public static str MsgTurnStillRunning => Todo.I18n("會話仍在執行，請稍後再試。");

	[Doc("改寫日誌時事件 id 為空給的訊息。")]
	public static str MsgEmptyEvId => Todo.I18n("事件 id 不能為空。");

	[Doc("改寫日誌時找不到指定事件給的訊息。")]
	public static str MsgEventNotFound => Todo.I18n("找不到指定的事件。");

	[Doc("DeleteTurn 收到的事件不是 TurnStart 時給的訊息。")]
	public static str MsgNotTurnStart => Todo.I18n("指定的事件不是一輪的開始。");

	[Doc("正在跑的輪次：會話 id → 該輪的取消源。用併發字典是為了讓重入判斷是原子的。")]
	readonly ConcurrentDictionary<str, CancellationTokenSource> _Running = new();

	[Doc($$"""
	每個會話「當前這一輪已完成收尾」的信號; 沒有在跑的輪時沒有條目。

	*為何需要它*: {{nameof(Rewind)}}／{{nameof(DeleteTurn)}} 必須先確認引擎真的收完尾
	(補寫完 TurnEnd), 否則改寫日誌之後收尾還會寫進來。取消只是請求, 完成信號才是「已停止」。
	""")]
	readonly ConcurrentDictionary<str, TaskCompletionSource> _TurnDone = new();

	[Doc($$"""
	服務生命週期的取消源：{{nameof(Dispose)}} 時觸發。

	*為何需要*: 背景的標題生成是 detached 任務，若只綁呼叫方的一次性令牌，
	應用退出或宿主換服務時它會一直跑到供應商那邊超時；綁在這裡才能隨服務一起收掉。
	*不與每輪的令牌混用*: 一輪結束不該取消其他會話的收尾工作。
	""")]
	readonly CancellationTokenSource _LifetimeCts = new();

	[Doc("最近一次標題生成工作的欄位；對外只透過 LastTitleTask 讀取。")]
	Task? _LastTitleTask;

	[Doc("""
	每個會話上一次寫進日誌的系統提示「穩定鍵」(見 {{nameof(MkSysPromptKey)}})。

	*用途*: 系統提示每步都會重組，但內容多半不變; 每步都寫一條會讓日誌暴增，
	故只在穩定鍵改變時追加一條 SystemPrompt 事件。
	*為何不做清理*: 會話刪除或 fork 後留著舊字串只是幾 KB 記憶體;
	清理需要掛到刪除／fork 路徑上，換來的收益不值得。
	""")]
	readonly ConcurrentDictionary<str, str> _LastSysPromptKey = new();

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
		// 默認裝上真的生成器；這是「默認行為」，測試要改用固定值時再換掉它。
		this.TitleGen = new SvcTitleGen(Store, Llm, Cfg);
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

	[Doc($$"""
	從既有會話的某個事件點複製出新會話。

	*錯誤型別*: 來源不存在、截止事件找不到都是呼叫方用錯，一律拋
	{{nameof(ArgumentException)}} 並附上參數名，訊息取自本類的 `Msg*` 常量。
	ACP 端目前把這類例外映射成 -32602（參數不合法）；要讓「會話不存在」變成 -32002，
	需要一個專用例外型別，本輪未引入，故 ACP 只能先回 -32602。
	""")]
	public async Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		// 1: 來源會話必須存在。不存在就是呼叫方給錯 id，直接拋。
		var Src = await Store.Get(SessId, Ct)
			?? throw new ArgumentException(MsgSessNotFound, nameof(SessId));

		// 2: 讀出前綴。FromEvId 為 null 表示全部；否則讀到該事件（含）為止。
		//    SessMeta 事件不複製：新會話的 Create 會寫一份屬於它自己的中繼資料。
		var Prefix = new List<SessEv>();
		var Found = FromEvId is null;
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			Ct.ThrowIfCancellationRequested();
			if (Ev.Type != ESessEvType.SessMeta) {
				Prefix.Add(Ev);
			}
			if (FromEvId is not null && Ev.Id == FromEvId) {
				Found = true;
				break;
			}
		}
		if (!Found) {
			throw new ArgumentException(MsgEvNotFound, nameof(FromEvId));
		}

		// 3: 建新會話。ParentId 指向來源，故任何時候都看得出它是從哪裡長出來的。
		var NewMeta = await Store.Create(new SessMeta {
			Cwd = Src.Cwd,
			Model = Src.Model,
			Title = Src.Title,
			ParentId = SessId,
		}, Ct);

		// 4: 逐條複製。
		//    *事件 id 與時間戳原樣保留*：id 是穩定標識（日誌、界面、ACP 都可能引用它），
		//    重編號會讓「引用某事件」全部失效；時間戳保留才能看出這些事實原本發生在何時。
		//    新會話的日誌因此與來源共享一段前綴，這是「複製」而不是「重演」的語義。
		//    *失敗時不刪新會話*：存儲沒有刪除方法；半成品會出現在列表裡，
		//    但它有自己的 id、ParentId 與日誌，看得出來是哪次分叉失敗留下的。
		foreach (var Ev in Prefix) {
			Ct.ThrowIfCancellationRequested();
			var Copy = CloneEv(Ev);

			// 附件要一併複製：事件只記引用，引用指向來源會話的檔案；
			// 換機器或清理來源之後，新會話的歷史就會讀不到圖。
			if (Ev.Attachments is { Count: > 0 }) {
				var Imgs = new List<ImgIn>(Ev.Attachments.Count);
				foreach (var Ref in Ev.Attachments) {
					Imgs.Add(await Store.ReadAttachment(SessId, Ref, Ct));
				}
				Copy.Attachments = await Store.AppendAttachments(NewMeta.Id, Imgs, Ct);
			}
			await Store.Append(NewMeta.Id, Copy, Ct);
		}
		return NewMeta;
	}

	[Doc($$"""
	跑一輪提示，直到本輪結束才返回。

	*錯誤型別*: 入口參數不對（空會話 id、空提示、會話不存在）一律拋
	{{nameof(ArgumentException)}}，訊息取自本類的 `Msg*` 常量，參數名指向 {{nameof(PromptReq)}}。
	ACP 端目前把 {{nameof(ArgumentException)}} 統一映射成 -32602；「會話不存在」理論上更適合 -32002，
	但那需要專用例外型別，本輪未引入（見 {{nameof(MsgSessNotFound)}} 的說明）。
	*重入*: 同一會話已有在跑的一輪時拋 {{nameof(InvalidOperationException)}}，由呼叫方先取消或等它結束。
	""")]
	public async Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		// 1: 前置校驗。這些錯誤是呼叫方用錯，直接拋，不寫進會話日誌。
		if (str.IsNullOrWhiteSpace(Req.SessId)) {
			throw new ArgumentException(MsgEmptySessId, nameof(Req));
		}
		if (str.IsNullOrWhiteSpace(Req.Text) && (Req.Images is null || Req.Images.Count == 0)) {
			throw new ArgumentException(MsgEmptyPrompt, nameof(Req));
		}
		var SessId = Req.SessId;
		var Meta = await Store.Get(SessId, Ct)
			?? throw new ArgumentException(MsgSessNotFound, nameof(Req));

		// 2: 佔位。TryAdd 是原子的，兩個並發 Prompt 只會有一個成功。
		var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		if (!_Running.TryAdd(SessId, Cts)) {
			Cts.Dispose();
			throw new InvalidOperationException(MsgTurnBusy);
		}
		// 完成信號與佔位同時建立: 等它的人才不會看到「佔位了但沒有信號」的縫隙。
		var Done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_TurnDone[SessId] = Done;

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
			// TurnEnd 已落盤之後才發完成信號: 等信號的人看到的就是「日誌已經收完」。
			if (_TurnDone.TryRemove(SessId, out var DoneCtx)) {
				DoneCtx.TrySetResult();
			}
			Cts.Dispose();
		}

		// 10: 首輪正常結束後補一次標題。放在 `_Running` 清掉之後、且不等待它：
		//     標題請求既不該讓會話還被當成「有一輪在跑」，也不該讓 Prompt 多等一次模型。
		//     失敗只留一條警告，絕不影響本輪的停止原因或日誌。
		if (StopReason == SvcStopReason.EndTurn && TitleGen is not null) {
			LaunchTitleGen(SessId);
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

	[Doc($$"""
	把會話截斷到指定事件之前(該事件與之後全部移除)。

	*流程*: 校驗 → 若有在跑的輪先取消並等它收尾 → 存儲層原子截斷。
	*為何先等收尾*: 這一輪的 finally 會用 CT.None 補寫 TurnEnd;
	若先截斷再收尾, 那條 TurnEnd 會落在新的日誌結尾, 截斷就不完整了。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(BeforeEvId)}}][分界事件 id; 它本身也會被移除。]
	#Throw[{{nameof(ArgumentException)}}][會話不存在、id 為空或事件找不到時。]
	""")]
	public async Task Rewind(str SessId, str BeforeEvId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			throw new ArgumentException(MsgEmptySessId, nameof(SessId));
		}
		if (str.IsNullOrWhiteSpace(BeforeEvId)) {
			throw new ArgumentException(MsgEmptyEvId, nameof(BeforeEvId));
		}
		if (await Store.Get(SessId, Ct) is null) {
			throw new ArgumentException(MsgSessNotFound, nameof(SessId));
		}
		await CancelAndWaitIdle(SessId, Ct);
		var Ok = await Store.TruncateBefore(SessId, BeforeEvId, Ct);
		if (!Ok) {
			throw new ArgumentException(MsgEventNotFound, nameof(BeforeEvId));
		}
		// 系統提示的去重鍵是相對於舊日誌的; 歷史變了, 下一次要重新記一條。
		_LastSysPromptKey.TryRemove(SessId, out _);
	}

	[Doc($$"""
	刪掉一整輪: 從指定 TurnStart 開始, 到第一個 TurnEnd 或下一個 TurnStart(先到者)。

	*為何不是「刪到日誌結尾」*: 這一輪可能沒有 TurnEnd(崩潰或工具卡住),
	若直接刪到結尾, 會把後面正常的輪一起吃掉。故以「下一個 TurnStart 之前」為硬邊界。

	*為何先等收尾*: 同 {{nameof(Rewind)}}——收尾補寫的 TurnEnd 可能落在刪除之後。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(TurnStartEvId)}}][該輪 TurnStart 的 id。]
	#Throw[{{nameof(ArgumentException)}}][會話不存在、事件找不到, 或不是 TurnStart 時。]
	#Throw[{{nameof(InvalidOperationException)}}][這一輪在時限內沒有收尾時。]
	""")]
	public async Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct) {
		await RemoveTurn(SessId, TurnStartEvId, Ct);
	}

	[Doc($$"""
	刪掉指定的一整輪, 供「編輯後重送」使用。

	*與 {{nameof(DeleteTurn)}} 的差別*: 行為相同, 差別在語義與呼叫方;
	編輯重送要的是「把這一輪全部移除」, 不是「刪掉某條訊息」。
	保留兩個名字是為了讓呼叫端的意圖清楚, 也方便日後只調整其中一種行為。
	""")]
	public async Task RewindTurn(str SessId, str TurnStartId, CT Ct) {
		await RemoveTurn(SessId, TurnStartId, Ct);
	}

	[Doc($$"""
	刪掉一整輪的共用實現。

	*邊界怎麼算*: 從 `TurnStartId` 往後掃, 遇到 TurnEnd 就以它為最後一條;
	先遇到下一個 TurnStart 就刪到它的前一條; 兩者都沒有就刪到日誌結尾。
	回傳的 `LastEvId` 保證不是 null(最起碼是 TurnStart 本身), 故存儲層
	不需要「刪到結尾」的特殊語義。
	""")]
	async Task RemoveTurn(str SessId, str TurnStartEvId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			throw new ArgumentException(MsgEmptySessId, nameof(SessId));
		}
		if (str.IsNullOrWhiteSpace(TurnStartEvId)) {
			throw new ArgumentException(MsgEmptyEvId, nameof(TurnStartEvId));
		}
		if (await Store.Get(SessId, Ct) is null) {
			throw new ArgumentException(MsgSessNotFound, nameof(SessId));
		}
		await CancelAndWaitIdle(SessId, Ct);

		// 1: 先定位界線。流式讀, 不把整份日誌留在記憶體。
		var FoundStart = false;
		str? LastInTurn = null;
		str? LastEvId = null;
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			if (!FoundStart) {
				if (Ev.Id != TurnStartEvId) {
					continue;
				}
				// 2: 找到 id 還不夠: 它必須真的是某一輪的開始, 否則呼叫方理解錯了。
				if (Ev.Type != ESessEvType.TurnStart) {
					throw new ArgumentException(MsgNotTurnStart, nameof(TurnStartEvId));
				}
				FoundStart = true;
				LastEvId = Ev.Id;
				continue;
			}

			// 3: 下一個 TurnStart 先到: 這一輪到此為止, 不吃掉下一輪。
			if (Ev.Type == ESessEvType.TurnStart) {
				break;
			}
			LastEvId = Ev.Id;
			if (Ev.Type == ESessEvType.TurnEnd) {
				LastInTurn = Ev.Id;
				break;
			}
		}
		if (!FoundStart) {
			throw new ArgumentException(MsgEventNotFound, nameof(TurnStartEvId));
		}
		// 4: 刪到 TurnEnd(若到尾才找到)、或 TurnStart 的前一條、或日誌結尾。
		var To = LastInTurn ?? LastEvId ?? TurnStartEvId;
		var Ok = await Store.DeleteRange(SessId, TurnStartEvId, To, Ct);
		if (!Ok) {
			throw new ArgumentException(MsgEventNotFound, nameof(TurnStartEvId));
		}
		_LastSysPromptKey.TryRemove(SessId, out _);
	}

	[Doc($$"""
	取消該會話在跑的輪, 並等它真正收完尾。

	*為何要循環*: 等待期間可能有人又開了一輪; 只要還有在跑的就繼續等。
	*沒有在跑的輪*: 直接返回, 不製造等待。
	""")]
	async Task CancelAndWaitIdle(str SessId, CT Ct) {
		while (true) {
			if (!_TurnDone.TryGetValue(SessId, out var Done)) {
				return;
			}
			if (_Running.TryGetValue(SessId, out var Cts)) {
				try {
					Cts.Cancel();
				}
				catch (ObjectDisposedException) {
					// 這一輪剛好收尾完並釋放了令牌源; 繼續等完成信號即可。
				}
			}

			// 1: 等待要有上限: 工具不理會取消時, 不能讓呼叫方永遠等下去。
			var Finished = await Task.WhenAny(
				Done.Task
				, Task.Delay(TurnWaitTimeout, Ct)
			).ConfigureAwait(false);
			if (!ReferenceEquals(Finished, Done.Task)) {
				// 2: 外部取消與逾時都是「這條 Task.Delay 先完成」, 用 Ct 區分。
				Ct.ThrowIfCancellationRequested();
				throw new InvalidOperationException(MsgTurnStillRunning);
			}
		}
	}

		[Doc($$"""
	跟隨一個會話：先回放既有事件，再接上實時事件。

	*為何先用 Seen 再清空*: 訂閱必須早於回放，否則「回放與訂閱之間」追加的事件會漏掉；
	但這樣回放期間收到的事件可能已經在日誌裡，故回放期用一份 id 集合去重。
	那集合的大小等於會話歷史長度，不能長留，故回放結束、把已排隊的重複事件清掉之後就整份丟棄。
	*殘留窗口*: 一條事件若在「回放讀完」與「清空集合」之間才被廣播，仍可能重複送一次；
	重複項的 id 相同，消費端按 id 去重即可，且窗口只有一條事件，故不為它引入額外的序號契約。
	""")]
	public async IAsyncEnumerable<SessEv> Follow(
		str SessId,
		[EnumeratorCancellation] CT Ct
	) {
		// 1: 先訂閱再回放，才不會漏掉「回放與訂閱之間」追加的事件。
		var Reader = Hub.Subscribe(SessId, out var Ch);
		var Seen = new HashSet<str>(StringComparer.Ordinal);
		try {
			await foreach (var Ev in Store.Read(SessId, Ct)) {
				Seen.Add(Ev.Id);
				yield return Ev;
			}

			// 2: 回放結束。先把「回放期間已排隊且已回放過」的事件吃掉：
			//    它們是重複的，且必須在下一個 await 之前處理，否則會被當成新事件送出去。
			while (Reader.TryRead(out var Queued)) {
				if (Seen.Contains(Queued.Id)) {
					continue;
				}
				yield return Queued;
			}
			// 3: 去重集合只在回放期有用，現在整份丟掉，跟隨一段長會話不再額外佔記憶體。
			Seen.Clear();

			// 4: 之後接上實時事件；此時 channel 裡只會有回放之後新追加的事件。
			while (true) {
				SessEv Ev;
				try {
					Ev = await Reader.ReadAsync(Ct);
				}
				catch (ChannelClosedException) {
					yield break;
				}
				yield return Ev;
			}
		}
		finally {
			Seen.Clear();
			Hub.Unsubscribe(SessId, Ch);
		}
	}

	[Doc($$"""
	啟動一次背景標題生成，並把把手留給呼叫方。

	*為何要覆蓋上一個把手*: 同一個引擎只保留最近一次的背景工作引用，
	既不累積任務物件，又讓呼叫方在完成之後仍讀得到它。
	#Prm[{{nameof(SessId)}}][會話 id。]
	""")]
	void LaunchTitleGen(str SessId) {
		// 1: 先啟動再登記；任務可能瞬間完成，但登記的仍是同一個已完成任務，讀取端不受影響。
		var Task = GenTitleSafe(SessId);
		_LastTitleTask = Task;
	}

	[Doc($$"""
	在背景生成標題；任何例外都只記警告。

	*取消*: 綁服務生命週期令牌，{{nameof(Dispose)}} 時一併收掉，不會留在背景等供應商超時。
	#Prm[{{nameof(SessId)}}][會話 id。]
	""")]
	async Task GenTitleSafe(str SessId) {
		var Gen = TitleGen;
		if (Gen is null) {
			return;
		}
		try {
			await Gen.GenTitle(SessId, _LifetimeCts.Token);
		}
		catch (OperationCanceledException) when (_LifetimeCts.IsCancellationRequested) {
			// 服務正在收尾：這是預期結束，不必留下警告。
		}
		catch (Exception Ex) {
			AppLog.Warn($"會話 '{SessId}' 的標題生成失敗（已忽略）：{Ex.Message}");
		}
	}

	[Doc($$"""
	收掉本服務擁有的背景工作與在跑的輪次。

	*為何需要*: {{nameof(SvcAgent)}} 是單例，行程結束或容器換實例時，
	背景標題生成與未完成的輪次都該一起停；否則它們會拿著已失效的依賴繼續跑。
	*順序*: 先取消生命週期（擋掉新的背景工作），再取消各輪，最後釋放令牌源。
	""")]
	public void Dispose() {
		// 1: 生命週期令牌：背景標題生成以它為父。
		_LifetimeCts.Cancel();
		// 2: 各會話在跑的一輪。
		foreach (var Pair in _Running) {
			try {
				Pair.Value.Cancel();
			}
			catch (ObjectDisposedException) {
				// 這一輪剛好收尾完並釋放了令牌源；沒有可取消的東西。
			}
		}
		// 3: 把手與令牌源一併放掉；之後不會再有新的背景工作。
		_LastTitleTask = null;
		_LifetimeCts.Dispose();
	}

	[Doc("""
	複製一條事件。
	*為何用一次序列化而不是逐欄位賦值*: SessEv 的欄位還會跟著協議長（例如 TodoJson 就是後加的）；
	逐一抄欄位遲早漏掉新欄位，而漏掉的欄位在分叉後會靜默消失。走源生成的 JSON 上下文
	既不會漏，也仍是 AOT 安全的路徑。
	""")]
	static SessEv CloneEv(SessEv Ev) {
		var Json = AppJson.Inst.Serialize(Ev, AppJsonCtx.Default.SessEv);
		return AppJson.Inst.Deserialize(Json, AppJsonCtx.Default.SessEv)
			?? throw new InvalidOperationException(Todo.I18n("複製會話事件失敗。"));
	}

	[Doc("決定本次請求用的模型；會話級設定優先於全局默認，單輪覆蓋又在兩者之上。")]
	[Doc("""
	決定本次請求用的模型；會話級設定優先於全局默認，單輪覆蓋又在兩者之上。

	*為何不能只用 `??`*: 舊會話的 `Model` 可能是空字串（早期版本沒有寫入），
	空字串不是 null，`??` 不會落到配置默認值，於是明明配置了模型卻報「沒有可用的模型」。
	故每一層都要先判空白再往下一層。
	""")]
	str ResolveModel(str? Override, SessMeta Meta) {
		var Model = str.IsNullOrWhiteSpace(Override)
			? (str.IsNullOrWhiteSpace(Meta.Model) ? Cfg.Cur.Model : Meta.Model)
			: Override;
		if (str.IsNullOrWhiteSpace(Model)) {
			throw new InvalidOperationException(Todo.I18n("沒有可用的模型：請在會話或配置裡指定。"));
		}
		return Model;
	}

	[Doc("組裝送給模型的一次請求：系統提示在最前，歷史在後，工具聲明在頂層。")]
	async Task<LlmReq> MkLlmReq(str SessId, str Cwd, str Model, CT Ct) {
		var Sys = await PromptBuilder.BuildSystem(SessId, Cwd, Ct);
		// 系統提示是模型可見的輸入, 必須能從日誌回答「當時看到什麼」;
		// 內容沒變就不重寫, 否則每步一條會把會話日誌撐大。
		await TryRecordSystemPrompt(SessId, Sys);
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
	必要時把本步的系統提示寫進日誌。

	*比較的是字串*: 系統提示裡含時間（環境事實段），故嚴格說每步都可能不同;
	但時間只到秒，同一輪的多步常常同秒，且「差幾秒」對事後追查沒有價值。
	先用整串相等判斷，夠用且實作最簡單。
	""")]
	async Task TryRecordSystemPrompt(str SessId, str Sys) {
		var Key = MkSysPromptKey(Sys);
		if (_LastSysPromptKey.TryGetValue(SessId, out var Last) && str.Equals(Last, Key, StringComparison.Ordinal)) {
			return;
		}
		await TryAppend(Store, Hub, SessId, SessEvMk.SystemPromptEv(Sys), null);
		_LastSysPromptKey[SessId] = Key;
	}

	[Doc("""
	把系統提示化成「穩定鍵」：去掉每步都會變的時鐘行。

	*為何不能直接比整串*: 環境事實段含當前時間(到毫秒)，每步都不同;
	直接比會讓 SystemPrompt 事件變成每步一條，正是這個去重要避免的。
	*去掉哪些*: `當前時間：` 與 `Unix 毫秒：` 兩行; 其餘(工作目錄、說明檔、工具、技能)照比，
	故真正會影響模型行為的變更仍會留下新的一條。
	""")]
	static str MkSysPromptKey(str Sys) {
		var Lines = Sys.Split('\n');
		for (var i = 0; i < Lines.Length; i++) {
			var Line = Lines[i];
			if (Line.StartsWith("當前時間：", StringComparison.Ordinal)
				|| Line.StartsWith("Unix 毫秒：", StringComparison.Ordinal)) {
				Lines[i] = "";
			}
		}
		return string.Join('\n', Lines);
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
