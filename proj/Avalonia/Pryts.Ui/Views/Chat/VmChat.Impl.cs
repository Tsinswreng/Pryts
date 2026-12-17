namespace Pryts.Ui.Views.Chat;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Biz.LocalClient.Infra.Cfg;
using Pryts.Client.Infra.Cfg;

// 實現文件：只放 VmChat 的函數實現，聲明見 VmChat.cs。

public partial class VmChat {

	protected partial VmChat() {
		// 1: 容器可能還沒註冊 IAgentSvc（單獨預覽、單元測試），取不到就留 null；
		//    狀態列會說明未就緒，按鈕仍是安全的空操作，不可讓構造器拋。
		Agent = TryGetSvc<IAgentSvc>();
		// 斜線命令要用到存儲與壓縮器；取不到時各自回「未就緒」，不影響一般發送。
		Store = TryGetSvc<ISessionStore>();
		Compactor = TryGetSvc<ICompactor>();
		WireProjector();
		WireSlash();
		StatusText = Agent is null
			? Todo.I18n("未就緒：會話服務尚未註冊")
			: Todo.I18n("尚未選擇會話");
	}

	public partial VmChat(IAgentSvc Agent) : this() {
		this.Agent = Agent;
		StatusText = Todo.I18n("尚未選擇會話");
		Init();
	}

	public static partial VmChat Mk() {
		var Vm = new VmChat();
		Vm.Init();
		return Vm;
	}

	public static partial VmChat Mk(
		IAgentSvc? Agent,
		ISessionStore? Store = null,
		ICompactor? Compactor = null
	) {
		var Vm = new VmChat();
		Vm.Agent = Agent;
		Vm.Store = Store;
		Vm.Compactor = Compactor;
		Vm.Slash.Agent = Agent;
		Vm.Slash.Store = Store;
		Vm.Slash.Compactor = Compactor;
		Vm.StatusText = Agent is null
			? Todo.I18n("未就緒：會話服務尚未註冊")
			: Todo.I18n("尚未選擇會話");
		Vm.Init();
		return Vm;
	}

	[Doc("把投影器的兩個顯示集合與回呼接到本 Vm（兩者共用同一實例）。")]
	void WireProjector() {
		Projector.Items = Items;
		Projector.Trail = Trail;
		Projector.TodoArrived = ApplyTodos;
		Projector.UsageArrived = Ev => {
			UsageText = Todo.I18n(
				$"用量：輸入 {Ev.InTokens?.ToString() ?? "?"}／輸出 {Ev.OutTokens?.ToString() ?? "?"}"
				+ (Ev.CacheHitTokens is null ? "" : $"／快取 {Ev.CacheHitTokens}")
			);
		};
	}

	[Doc("把斜線執行器的依賴同步成自己的（依賴只有一份聲明處）。")]
	void WireSlash() {
		Slash.Agent = Agent;
		Slash.Store = Store;
		Slash.Compactor = Compactor;
	}

	public partial bool IsReady {
		get {
			return Agent is not null;
		}
	}

	public partial str InputHint {
		get {
			var T = InputText.TrimStart();
			if (T.StartsWith('/')) {
				return SlashCmd.Usage();
			}
			if (T.StartsWith('@')) {
				return Todo.I18n("@ 檔案：路徑以本會話工作目錄為準（檔案補全尚未實作）。");
			}
			return "";
		}
	}

	public partial bool HasInputHint => !str.IsNullOrWhiteSpace(InputHint);

	public partial bool HasUsage {
		get {
			return !str.IsNullOrWhiteSpace(UsageText);
		}
	}

	public partial str PermDisplay {
		get {
			return CfgPermRead() == "readonly"
				? Todo.I18n("只讀模式")
				: Todo.I18n("完全權限");
		}
	}

	public partial bool CanSend {
		get {
			return !IsRunning
				&& (!str.IsNullOrWhiteSpace(InputText) || PendingImages.Count > 0);
		}
	}

	public partial bool CanStop {
		get {
			return IsRunning;
		}
	}

	public partial bool CanRegenerate {
		get {
			return !IsRunning && !str.IsNullOrWhiteSpace(LastUserText);
		}
	}

	public partial bool HasTodos {
		get {
			return Todos.Count > 0;
		}
	}

	public partial str TodoTitle {
		get {
			var DoneCount = Todos.Count(x => x.Done);
			return Todo.I18n($"待辦 {DoneCount}/{Todos.Count}");
		}
	}

	public partial bool HasImages {
		get {
			return PendingImages.Count > 0;
		}
	}

	public partial str ImageSummary {
		get {
			return PendingImages.Count == 0
				? ""
				: Todo.I18n($"已附加 {PendingImages.Count} 張圖片");
		}
	}

	private partial async Task<nil> UpdateModelAsync(str ModelId, CT Ct) {
		if (Store is null || str.IsNullOrWhiteSpace(SessionId)) {
			return NIL;
		}
		try {
			var Meta = await Store.Get(SessionId, Ct);
			if (Meta is null) {
				return NIL;
			}
			Meta.Model = ModelId;
			await Store.UpdateMeta(Meta, Ct);
			StatusText = Todo.I18n($"模型已切換：{ModelId}（下一輪生效）");
		} catch (Exception Ex) {
			ReportErr(Ex.Message);
		}
		return NIL;
	}

	[Doc("依配置與當前會話載入模型清單與選中項（多供應商攤平後的清單）。")]
	public partial async Task<nil> LoadModelsAsync(CT Ct) {
		Models.Clear();
		var Ctx = ModelCatalog.Load(AppCfg.Inst);
		foreach (var One in ModelCatalog.Flatten(Ctx)) {
			Models.Add(One);
		}
		OnPropertyChanged(nameof(HasModels));
		var Cur = "";
		if (Store is not null && !str.IsNullOrWhiteSpace(SessionId)) {
			var Meta = await Store.Get(SessionId, Ct);
			Cur = Meta?.Model ?? "";
		}
		// 比對口徑（lead 裁決）：「供應商/模型id」格式優先——Flatten 後的條目
		// 可組出該格式的完整引用；裸 id 回退比對，兼容存量會話 Meta.Model 只存裸 id。
		// 都落空再退顯示名，最後退第一個（未配置模型時保持空選）。
		SelectedModel = Models.FirstOrDefault(x => MkRef(x) == Cur)
			?? Models.FirstOrDefault(x => x.Id == Cur)
			?? Models.FirstOrDefault(x => x.Name == Cur)
			?? Models.FirstOrDefault();
		return NIL;
	}

	[Doc("""
	組出一個模型條目的「供應商/模型id」引用。
	兼容層合成的 default 條目 Provider 爲空時直接回裸 id——
	組出的引用要能被 ModelCatalog.Resolve 按同樣語義解析回來。
	""")]
	static str MkRef(ModelEntry Entry) {
		return str.IsNullOrWhiteSpace(Entry.Provider)
			? Entry.Id
			: $"{Entry.Provider}/{Entry.Id}";
	}

	public partial void OpenSession(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}

		// 1: 切斷舊會話的跟隨串流。不先取消的話，上一條 Follow 會一直活著並把舊事件送進來。
		StopFollow();

		// 2: 清空本會話的顯示狀態。投影器的中間狀態跟着重置（效-8 的另一半）。
		SessionId = SessId;
		Projector.Reset();
		IsRunning = false;
		ItemsChanged?.Invoke();

		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return;
		}

		// 2.5: 需-3 工作目錄配置層——按會話 Cwd 掛覆蓋層（Cwd 空傳空參＝摘除）。
		//     讀 meta 是異步的，而掛層要儘早（後續 LoadModels 讀配置就該吃到覆蓋）；
		//     先用引擎建會話時寫進 meta 的路徑，這裡同步取一次。
		Fire(ApplyWorkspaceCfgAsync(SessId, default));

		// 3: 開始跟隨：先回放既有事件，再收本輪實時事件。
		StatusText = Todo.I18n("載入歷史…");
		var Cts = new CancellationTokenSource();
		FollowCts = Cts;
		Slash.SessId = SessId;
		Fire(FollowAsync(SessId, Cts.Token));
		Fire(LoadModelsAsync(default));
	}

	[Doc($$"""
	以會話的工作目錄掛／換工作目錄配置層（需-3）。
	讀 meta 取 Cwd 後調 {{nameof(AppCfg)}}.{{nameof(AppCfg.SetWorkspaceDir)}}：
	Cwd 爲空傳空參（摘除覆蓋層，回到全局兩層）。
	""")]
	async Task<nil> ApplyWorkspaceCfgAsync(str SessId, CT Ct) {
		try {
			str Cwd = "";
			if (Store is not null) {
				var Meta = await Store.Get(SessId, Ct);
				Cwd = Meta?.Cwd ?? "";
			}
			AppCfg.Inst.SetWorkspaceDir(Cwd);
		} catch (Exception Ex) {
			// 掛層失敗不擋開會話：全局配置仍在，只是少了工作目錄覆蓋；記日誌留痕。
			AppLog.Warn($"[VmChat] 掛工作目錄配置層失敗（會話 {SessId}）：{Ex.Message}");
		}
		return NIL;
	}

	public partial void Send() {
		Fire(SendAsync(InputText, default));
	}

	public partial void Stop() {
		// 只停當前顯示會話的輪次：切走之後按停止，不該去停別的會話正在跑的工作。
		if (!str.IsNullOrEmpty(TurnSessId) && TurnSessId != SessionId) {
			StatusText = Todo.I18n("此會話沒有進行中的回覆");
			return;
		}

		// 兩條路一起斷：本輪自己的令牌讓 Prompt 立刻結束，會話服務的 Cancel 則負責
		// 中止它那邊正在跑的工具與串流。任何一條都不該單獨依賴。
		try {
			TurnCts?.Cancel();
		}
		catch (ObjectDisposedException) {
			// 這一輪剛好收尾：沒有可取消的輪次。
		}
		Agent?.Cancel(SessionId);
		StatusText = Todo.I18n("停止中…");
	}

	public partial void BeginEdit(VmChatUserItem Item) {
		// 同時只能編輯一條：先把其他條退出編輯模式。
		foreach (var Other in Items.OfType<VmChatUserItem>()) {
			if (!ReferenceEquals(Other, Item)) {
				Other.CancelEdit();
			}
		}
		Item.BeginEdit();
	}

	public partial void CancelEdit(VmChatUserItem Item) {
		Item.CancelEdit();
	}

	public partial void CommitEdit(VmChatUserItem Item) {
		var Text = (Item.EditText ?? "").Trim();
		if (str.IsNullOrWhiteSpace(Text)) {
			ReportErr(Todo.I18n("編輯後的訊息不能是空的。"));
			return;
		}
		Item.CancelEdit();
		Fire(CommitEditAsync(Item.TurnStartId, Text, default));
	}

	[Doc("截斷整輪後用新文字重送；截斷成功才送出。")]
	private partial async Task<nil> CommitEditAsync(str TurnStartId, str Text, CT Ct) {
		if (Agent is null || str.IsNullOrEmpty(SessionId)) {
			ReportErr(Todo.I18n("引擎尚未就緒，無法編輯重發。"));
			return NIL;
		}
		if (str.IsNullOrEmpty(TurnStartId)) {
			ReportErr(Todo.I18n("這條訊息不屬於任何一輪，無法編輯。"));
			return NIL;
		}
		try {
			await Agent.RewindTurn(SessionId, TurnStartId, Ct);
			OpenSession(SessionId);
			await SendAsync(Text, Ct);
		} catch (OperationCanceledException) {
			throw;
		} catch (Exception Ex) {
			ReportErr(Ex.Message);
		}
		return NIL;
	}

	[Doc("刪掉一整輪, 然後重讀會話。")]
	private partial async Task<nil> DeleteTurnAsync(str TurnStartId, CT Ct) {
		if (Agent is null || str.IsNullOrEmpty(SessionId)) {
			ReportErr(Todo.I18n("引擎尚未就緒，無法刪除。"));
			return NIL;
		}
		if (str.IsNullOrEmpty(TurnStartId)) {
			ReportErr(Todo.I18n("這條訊息不屬於任何一輪，無法刪除。"));
			return NIL;
		}
		try {
			await Agent.DeleteTurn(SessionId, TurnStartId, Ct);
			OpenSession(SessionId);
			StatusText = Todo.I18n("已刪除該輪。");
		} catch (OperationCanceledException) {
			throw;
		} catch (Exception Ex) {
			ReportErr(Ex.Message);
		}
		return NIL;
	}

	public partial void NotifyEditLoaded() {
		StatusText = Todo.I18n("訊息已放回輸入框；修改後送出即為新的一輪（自動截斷待引擎支援）");
	}

	public partial void Regenerate() {
		Fire(RegenerateAsync(default));
	}

	public partial void AddImage(ImgIn Image) {
		PendingImages.Add(Image);
		OnPropertyChanged(nameof(HasImages));
		StatusText = ImageSummary;
	}

	public partial void ClearImages() {
		PendingImages.Clear();
		OnPropertyChanged(nameof(HasImages));
	}

	public partial void ToggleTodo() {
		TodoExpanded = !TodoExpanded;
	}

	public partial void ApplyTodos(str? TodoJson) {
		var Parsed = TodoJsonReader.Parse(TodoJson);
		Todos.Clear();
		foreach (var One in Parsed) {
			Todos.Add(new VmChatTodoItem { Text = One.Text, Done = One.Done });
		}
		OnPropertyChanged(nameof(HasTodos));
		OnPropertyChanged(nameof(TodoTitle));
	}

	public partial void ReportErr(str Message) {
		// 調-2: 界面錯誤不只上畫面，也要進日誌——使用者事後回報「剛才出錯了」時，
		// 日誌檔裡必須查得到痕跡，而不是只能靠復現。
		AppLog.Warn($"[VmChat] {Message}");
		AddItem(new VmChatErrItem { Text = Message });
		StatusText = Message;
	}

	public partial void AddInfo(str Text) {
		AddItem(new VmChatInfoItem { Text = Text });
	}

	public partial async Task<nil> RunSlashAsync(SlashCmd Cmd, CT Ct) {
		// 派發前同步會話 id：測試與外部呼叫可能直接改 SessionId 而不經 OpenSession，
		// 執行器讀自己的 SessId，這裡保證兩者一致（單一同步點）。
		Slash.SessId = SessionId;
		Slash.Agent = Agent;
		Slash.Store = Store;
		Slash.Compactor = Compactor;
		// 權限讀寫的可替換入口同樣轉發（測試注入；默認走全局配置）。
		Slash.ReadPermCfg = ReadPermCfg ?? (() => CfgPermRead());
		Slash.WritePermCfg = WritePermCfg;
		// 派發給執行器；結果统一轉成氣泡與狀態列，命令本身不進日誌不送模型。
		var Rtn = await Slash.Run(Cmd, Ct);
		if (Rtn.IsError) {
			ReportErr(Rtn.Text);
			return NIL;
		}
		AddInfo(Rtn.Text);
		StatusText = Rtn.Text;
		// /clear 成功後執行器只回新會話 id；切換由這裡（Vm）做，執行器不碰顯示。
		if (!str.IsNullOrWhiteSpace(Rtn.NewSessId)) {
			ClearImages();
			OpenSession(Rtn.NewSessId);
			SessionSwitched?.Invoke(Rtn.NewSessId);
		}
		return NIL;
	}

	public partial str CfgPermRead() {
		try {
			return ReadPermCfg?.Invoke() ?? AppCfg.Inst.Get(KeysAppCfg.PermMode);
		}
		catch (Exception) {
			// 配置尚未 Setup 時就當默認值；查詢權限不該讓命令崩掉。
			return "full";
		}
	}

	public partial void RunPerm(str Mode) {
		// 視圖選單的入口：組一條 /perm 命令走執行器，結果照命令的統一顯示路徑。
		Fire(RunSlashAsync(SlashCmd.Parse($"/perm {Mode}"), default));
	}

	public partial async Task<nil> SavePermAsync(CT Ct) {
		try {
			await AppCfg.Inst.Save(Ct);
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Todo.I18n("保存權限設定失敗：") + Ex.Message));
		}
		return NIL;
	}

	private static partial str PermText(str Value) {
		return Value == "readonly"
			? Todo.I18n("只讀")
			: Todo.I18n("完全");
	}

	public partial async Task<nil> SendAsync(str? Text, CT Ct) {
		// 1: 前置條件。任何一條不成立都只改狀態列，不拋到 UI 事件處理器裡。
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		if (str.IsNullOrWhiteSpace(SessionId)) {
			StatusText = Todo.I18n("尚未選擇會話");
			return NIL;
		}
		if (IsRunning) {
			StatusText = Todo.I18n("上一輪尚未結束");
			return NIL;
		}

		var Body = (Text ?? InputText).Trim();
		var Images = PendingImages.ToList();
		if (Body.Length == 0 && Images.Count == 0) {
			StatusText = Todo.I18n("請輸入內容或附上一張圖片");
			return NIL;
		}

		// 2: 斜線命令：不進日誌、不送模型。命令自己負責把結果顯示成提示氣泡。
		var Cmd = SlashCmd.Parse(Body);
		if (Cmd.Kind != ESlashCmdKind.None) {
			InputText = "";
			await RunSlashAsync(Cmd, Ct);
			return NIL;
		}

		// 3: 立刻清掉輸入區，讓使用者能繼續打字；送出失敗時狀態列會說明。
		LastUserText = Body;
		InputText = "";
		ClearImages();
		IsRunning = true;
		UsageText = "";
		StatusText = Todo.I18n("生成中…");

		// 本輪的取消源。外部令牌與 Stop 都能中止它。
		// 記住本輪屬於哪個會話：跑完之前使用者可能已切走，收尾時不能去改別的會話的畫面。
		var TurnSess = SessionId;
		using var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		TurnCts = Cts;
		TurnSessId = TurnSess;
		var Sink = new ChatEvSink(this, TurnSess);
		try {
			var Stop = await Agent.Prompt(
				new PromptReq {
					SessId = SessionId,
					Text = Body.Length == 0 ? null : Body,
					Images = Images.Count > 0 ? Images : null,
				},
				Sink,
				Cts.Token
			);
			// 續體可能不在 UI 線程（無同步上下文的宿主）；狀態與集合的改動一律排回去。
			RunOnUi(() => StatusText = StopText(Stop));
		}
		catch (OperationCanceledException) {
			// 取消不是錯誤：把已生成的內容留在畫面上，狀態列講清楚就好。
			RunOnUi(() => StatusText = Todo.I18n("已停止"));
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Ex.Message));
		}
		finally {
			// 收尾前把緩衝的增量刷乾淨，否則最後幾個字會停在緩衝區裡。
			Sink.FlushNow();
			// 期間可能已經開了新的一輪（切會話後重新發送）：那時的 TurnCts 是別人的，
			// 只有它還指向本輪時才清掉，否則 Stop 會突然失去目標。
			RunOnUi(() => {
				if (ReferenceEquals(TurnCts, Cts)) {
					TurnCts = null;
					TurnSessId = "";
				}
				// 已經切到別的會話時，這些狀態屬於舊會話，不能拿來覆蓋新會話的畫面。
				if (SessionId == TurnSess) {
					IsRunning = false;
					Projector.Streaming = null;
				}
			});
		}
		return NIL;
	}

	public partial async Task<nil> RegenerateAsync(CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		if (str.IsNullOrWhiteSpace(SessionId)) {
			StatusText = Todo.I18n("尚未選擇會話");
			return NIL;
		}
		if (!CanRegenerate) {
			StatusText = Todo.I18n("沒有可重新生成的內容");
			return NIL;
		}

		var SrcId = SessionId;
		var Body = LastUserText;
		try {
			// 1: 分叉出「最後一條用戶訊息之前」的歷史（分叉點由投影器定位，不掃界面集合）。
			//    這樣新會話的日誌不會多出一條重複的輸入，模型看到的歷史也與當時一致。
			SessMeta NewMeta;
			var FromEvId = Projector.PrefixOfLastUser();
			if (FromEvId is not null) {
				NewMeta = await Agent.Fork(SrcId, FromEvId, Ct);
			}
			else {
				// 功-4: 沒有「之前」可截時開空會話，但工作目錄與模型沿用原會話——
				// 重新生成不該把使用者悄悄換到另一個目錄或全局默認模型上。
				var Src = await Store.Get(SrcId, Ct) ?? throw new InvalidOperationException(
					Todo.I18n($"找不到來源會話：{SrcId}")
				);
				NewMeta = await Agent.CreateSess(Src.Cwd, Src.Model, Ct);
			}

			// 2: 切到新會話並在它上面重發。切換會清空畫面並由 Follow 回放前綴。
			OpenSession(NewMeta.Id);
			SessionSwitched?.Invoke(NewMeta.Id);
			await SendAsync(Body, Ct);
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Ex.Message));
		}
		return NIL;
	}

	public partial async Task<nil> FollowAsync(str SessId, CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		try {
			// 回放時成批套用, 不要一條事件排一次 UI 調度。
			// 每條都 Post 的話, 一百條歷史就是一百次「排隊→喚醒→佈局」, 切會話會卡一下;
			// 成批之後一次回調套完整批, 佈局只跑一次。
			var Batch = new List<SessEv>(64);
			await foreach (var Ev in Agent.Follow(SessId, Ct).WithCancellation(Ct)) {
				Batch.Add(Ev);
				if (Batch.Count < 64) {
					continue;
				}
				var Chunk = Batch.ToArray();
				Batch.Clear();
				RunOnUi(() => {
					foreach (var One in Chunk) {
						ApplyEv(One);
					}
				});
				await Task.Yield();
			}
			if (Batch.Count > 0) {
				var Tail = Batch.ToArray();
				RunOnUi(() => {
					foreach (var One in Tail) {
						ApplyEv(One);
					}
				});
			}
			// 效-8: 回放完成，去重集合整份丟棄（跟隨長會話不再常駐一份全量 HashSet）。
			Projector.CompactSeen();
		}
		catch (OperationCanceledException) {
			// 切換會話或關閉視圖：正常結束，不改狀態列。
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Ex.Message));
		}
		return NIL;
	}

	public partial void ApplyEv(SessEv Ev) {
		// 委派給投影器；氣泡增刪在鎖內做（測試與無界面宿主可能就地並行）。
		lock (UiLock) {
			Projector.Apply(Ev);
		}
		// 套用後通知統計消費端（主窗體的增量累計）；接收端出錯不該影響投影。
		try {
			EvApplied?.Invoke(Ev);
		} catch (Exception Ex) {
			AppLog.Warn($"[VmChat] EvApplied 接收端拋出：{Ex.Message}");
		}
	}

	public partial void RunOnUi(Action Act) {
		// 所有改動都經過同一把鎖：UI 線程本來就是串行的，但在測試或無界面宿主裡
		// 可能有多條來源就地執行；不加鎖會讓 ObservableCollection 被同時改。
		void Locked() {
			lock (UiLock) {
				Act();
			}
		}

		if (IsOnUi?.Invoke() == true) {
			Locked();
			return;
		}
		if (PostToUi is not null) {
			PostToUi(Locked);
			return;
		}
		// 沒有調度器（測試、無界面）：就地執行，順序與呼叫順序一致。
		Locked();
	}

	public partial void OnAssistantStart() {
		// 同一輪裡連續兩個 AssistantStart 只可能是前一顆氣泡沒收尾；先收掉再開新的。
		Projector.Streaming?.MarkStreamEnded();
		var Bubble = new VmChatAssistantItem {
			IsStreaming = true,
			// 串流氣泡也要記得自己屬於哪一輪，收尾時才有 TurnStart 可刪。
			TurnStartId = Projector.CurTurnStartIdAccessor,
		};
		Projector.Streaming = Bubble;
		AddItem(Bubble);
	}

	public partial void OnAssistantText(str Delta) {
		EnsureStreaming().AppendText(Delta);
	}

	public partial void OnAssistantThinking(str Delta) {
		EnsureStreaming().AppendThinking(Delta);
	}

	public partial void OnAssistantEnd() {
		// 不把 Streaming 清掉：串流結束後緊接著會來一條已提交的 AssistantMsg，
		// 那條要用同一個氣泡收尾。若這一輪根本沒有提交（取消／錯誤），
		// 由 Err 事件或下一輪的 AssistantStart 負責收掉，不會留下懸空引用。
		Projector.Streaming?.MarkStreamEnded();
	}

	public static partial str StopText(str? StopReason) {
		// 停止原因是運行期字串，不是編譯期常量，故不能用 switch 的常量模式；
		// 用相等比較才能直接引用 SvcStopReason 這個單一出處。
		if (str.IsNullOrEmpty(StopReason) || StopReason == SvcStopReason.EndTurn) {
			return Todo.I18n("完成");
		}
		if (StopReason == SvcStopReason.Cancelled) {
			return Todo.I18n("已停止");
		}
		if (StopReason == SvcStopReason.MaxSteps) {
			return Todo.I18n("已達步數上限");
		}
		if (StopReason == SvcStopReason.Error) {
			return Todo.I18n("失敗");
		}
		return Todo.I18n($"結束：{StopReason}");
	}

	[Doc("取得當前助手氣泡；沒有的話先建一個（少數供應商不發開始片段）。")]
	VmChatAssistantItem EnsureStreaming() {
		if (Projector.Streaming is not null) {
			return Projector.Streaming;
		}
		var Bubble = new VmChatAssistantItem {
			IsStreaming = true,
			TurnStartId = Projector.CurTurnStartIdAccessor,
		};
		Projector.Streaming = Bubble;
		AddItem(Bubble);
		return Bubble;
	}

	[Doc("新增一項並通知視圖滾動。")]
	void AddItem(VmChatItem Item) {
		Items.Add(Item);
		ItemsChanged?.Invoke();
	}

	[Doc("待辦清單變動後，把相關的計算屬性通知一次。")]
	void NotifyTodo() {
		OnPropertyChanged(nameof(HasTodos));
		OnPropertyChanged(nameof(TodoTitle));
	}

	[Doc("待送圖片變動後，把相關的計算屬性通知一次。")]
	void NotifyImages() {
		OnPropertyChanged(nameof(HasImages));
		OnPropertyChanged(nameof(ImageSummary));
		OnPropertyChanged(nameof(CanSend));
	}

	[Doc("取消並釋放當前跟隨串流。")]
	void StopFollow() {
		try {
			FollowCts?.Cancel();
		}
		catch (ObjectDisposedException) {
			// 已經收尾：沒有可取消的跟隨。
		}
		FollowCts?.Dispose();
		FollowCts = null;
	}

	[Doc("從容器解析服務；容器未建立或未註冊時回 null。取捨見類文檔（耦-2）。")]
	private static partial T? TryGetSvc<T>() where T : class {
		try {
			return Di.SvcProvider.GetService<T>();
		}
		catch (Exception) {
			return null;
		}
	}

	private static partial str MkTime(i64 UnixMs) {
		try {
			return DateTimeOffset.FromUnixTimeMilliseconds(UnixMs).ToLocalTime().ToString("HH:mm");
		} catch (ArgumentOutOfRangeException) {
			return "";
		}
	}
}

public partial class VmChat {
	public partial void DeleteTurnOf(str TurnStartId) {
		Fire(DeleteTurnAsync(TurnStartId, default));
	}

	public partial void ToggleProcess(VmChatProcessItem Item) {
		if (Item is null) {
			return;
		}
		Item.IsOpen = !Item.IsOpen;
		var Tools = Items.OfType<VmChatToolItem>()
			.Where(One => One.TurnStartId == Item.TurnStartId)
			.ToList();
		foreach (var One in Tools) {
			One.Collapsed = !Item.IsOpen;
		}
		Item.Label = Item.IsOpen
			? Todo.I18n($"已工作 · {Tools.Count} 步（收起）")
			: Todo.I18n($"已工作 · {Tools.Count} 步");
	}
}
