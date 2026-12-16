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
		ISessionStore? Store,
		ICompactor? Compactor
	) {
		var Vm = new VmChat();
		Vm.Agent = Agent;
		Vm.Store = Store;
		Vm.Compactor = Compactor;
		Vm.StatusText = Agent is null
			? Todo.I18n("未就緒：會話服務尚未註冊")
			: Todo.I18n("尚未選擇會話");
		Vm.Init();
		return Vm;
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

	[Doc("依配置與當前會話載入模型清單與選中項。")]
	public partial async Task<nil> LoadModelsAsync(CT Ct) {
		Models.Clear();
		foreach (var One in ModelCatalog.Parse(AppCfg.Inst.Get(KeysAppCfg.Models))) {
			Models.Add(One);
		}
		OnPropertyChanged(nameof(HasModels));
		var Cur = "";
		if (Store is not null && !str.IsNullOrWhiteSpace(SessionId)) {
			var Meta = await Store.Get(SessionId, Ct);
			Cur = Meta?.Model ?? "";
		}
		SelectedModel = Models.FirstOrDefault(x => x.Id == Cur)
			?? Models.FirstOrDefault();
		return NIL;
	}

	public partial void OpenSession(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}

		// 1: 切斷舊會話的跟隨串流。不先取消的話，上一條 Follow 會一直活著並把舊事件送進來。
		StopFollow();

		// 2: 清空本會話的顯示狀態。事件 id 也要清，否則重進同一會話時會被當成重複而整批丟掉。
		SessionId = SessId;
		_Seen.Clear();
		_AppliedIds.Clear();
		_LastUserIdx = -1;
		_ToolCards.Clear();
		_Streaming = null;
		Items.Clear();
		// 軌跡是事件投影, 切會話時必須跟著清, 否則上一個會話的事件會留在新會話的軌跡裡。
		Trail.Clear();
		Todos.Clear();
		NotifyTodo();
		LastUserText = "";
		UsageText = "";
		IsRunning = false;
		ItemsChanged?.Invoke();

		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return;
		}

		// 3: 開始跟隨：先回放既有事件，再收本輪實時事件。
		StatusText = Todo.I18n("載入歷史…");
		var Cts = new CancellationTokenSource();
		_FollowCts = Cts;
		Fire(FollowAsync(SessId, Cts.Token));
		Fire(LoadModelsAsync(default));
	}

	public partial void Send() {
		Fire(SendAsync(InputText, default));
	}

	public partial void Stop() {
		// 只停當前顯示會話的輪次：切走之後按停止，不該去停別的會話正在跑的工作。
		if (!str.IsNullOrEmpty(_TurnSessId) && _TurnSessId != SessionId) {
			StatusText = Todo.I18n("此會話沒有進行中的回覆");
			return;
		}

		// 兩條路一起斷：本輪自己的令牌讓 Prompt 立刻結束，會話服務的 Cancel 則負責
		// 中止它那邊正在跑的工具與串流。任何一條都不該單獨依賴。
		try {
			_TurnCts?.Cancel();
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

	private static str MkTrailSummary(SessEv Ev) {
		var T = Ev.Text ?? Ev.Result ?? Ev.ErrMsg ?? "";
		if (T.Length > 60) {
			T = T[..60] + "…";
		}
		return T.Replace("\n", " ");
	}

	public partial void NotifyEditLoaded() {
		StatusText = Todo.I18n("訊息已放回輸入框；修改後送出即為新的一輪（自動截斷待引擎支援）");
	}

	public partial void Regenerate() {
		Fire(RegenerateAsync(default));
	}

	public partial void AddImage(ImgIn Image) {
		PendingImages.Add(Image);
		NotifyImages();
		StatusText = ImageSummary;
	}

	public partial void ClearImages() {
		PendingImages.Clear();
		NotifyImages();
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
		NotifyTodo();
	}

	public partial void ReportErr(str Message) {
		AddItem(new VmChatErrItem { Text = Message });
		StatusText = Message;
	}

	public partial void AddInfo(str Text) {
		AddItem(new VmChatInfoItem { Text = Text });
	}

	public partial async Task<nil> RunSlashAsync(SlashCmd Cmd, CT Ct) {
		switch (Cmd.Kind) {
			case ESlashCmdKind.Clear:
				await RunClearAsync(Ct);
				break;
			case ESlashCmdKind.Compact:
				await RunCompactAsync(Ct);
				break;
			case ESlashCmdKind.Model:
				await RunModelAsync(Cmd.Arg, Ct);
				break;
			case ESlashCmdKind.Perm:
				await RunPermAsync(Cmd.Arg, Ct);
				break;
			default:
				// 未知命令不猜、不送模型；把可用命令整段回給使用者。
				AddInfo(Todo.I18n($"未知命令：{Cmd.Raw.Trim()}"));
				AddInfo(SlashCmd.Usage());
				StatusText = Todo.I18n("未知命令");
				break;
		}
		return NIL;
	}

	public partial async Task<nil> RunClearAsync(CT Ct) {
		if (Agent is null || Store is null) {
			AddInfo(Todo.I18n("未就緒：會話服務尚未註冊，無法清空。"));
			return NIL;
		}

		// 1: 讀當前會話，沿用它的工作目錄與模型。清空＝開新會話，不是刪日誌：
		//    事件只追加，舊會話仍完整留在清單裡。
		var Meta = await Store.Get(SessionId, Ct);
		if (Meta is null) {
			AddInfo(Todo.I18n("找不到當前會話，無法清空。"));
			return NIL;
		}
		var NewMeta = await Agent.CreateSess(Meta.Cwd, Meta.Model, Ct);

		// 2: 切過去。附帶的圖片屬於舊會話的草稿，一併清掉以免誤送。
		ClearImages();
		OpenSession(NewMeta.Id);
		SessionSwitched?.Invoke(NewMeta.Id);
		AddInfo(Todo.I18n($"已清空：開了一個新會話（{NewMeta.Id}），舊會話仍保留在清單裡。"));
		return NIL;
	}

	public partial async Task<nil> RunCompactAsync(CT Ct) {
		if (Compactor is null) {
			AddInfo(Todo.I18n("未就緒：壓縮器尚未註冊。"));
			return NIL;
		}
		if (str.IsNullOrWhiteSpace(SessionId)) {
			AddInfo(Todo.I18n("尚未選擇會話。"));
			return NIL;
		}

		try {
			// 無視閾值立即壓；回 false 代表歷史太短，沒有可壓的東西。
			var Done = await Compactor.ForceCompact(SessionId, Ct);
			AddInfo(Done
				? Todo.I18n("已壓縮上下文。")
				: Todo.I18n("歷史太短，無需壓縮。"));
		}
		catch (Exception Ex) {
			ReportErr(Todo.I18n("壓縮失敗：") + Ex.Message);
		}
		return NIL;
	}

	public partial async Task<nil> RunModelAsync(str Arg, CT Ct) {
		if (Store is null) {
			AddInfo(Todo.I18n("未就緒：會話存儲尚未註冊。"));
			return NIL;
		}
		var Meta = await Store.Get(SessionId, Ct);
		if (Meta is null) {
			AddInfo(Todo.I18n("找不到當前會話。"));
			return NIL;
		}

		// 沒有參數＝查詢。
		if (str.IsNullOrWhiteSpace(Arg)) {
			var Cur = str.IsNullOrWhiteSpace(Meta.Model)
				? Todo.I18n("（用全局預設）")
				: Meta.Model;
			AddInfo(Todo.I18n($"目前模型：{Cur}"));
			return NIL;
		}

		// 有參數＝切換，写回會話中繼資料；下一輪生效。
		Meta.Model = Arg.Trim();
		await Store.UpdateMeta(Meta, Ct);
		AddInfo(Todo.I18n($"已切換模型：{Meta.Model}（下一輪生效）"));
		return NIL;
	}

	public partial async Task<nil> RunPermAsync(str Arg, CT Ct) {
		// 沒有參數＝查詢。
		if (str.IsNullOrWhiteSpace(Arg)) {
			AddInfo(Todo.I18n($"目前權限：{PermText(CfgPermRead())}"));
			return NIL;
		}

		var Norm = Arg.Trim().ToLowerInvariant();
		if (Norm is not ("full" or "readonly")) {
			AddInfo(Todo.I18n("用法：/perm full 或 /perm readonly"));
			return NIL;
		}

		// 測試替身優先；正式路徑寫 AppCfg 並保存。引擎每次取配置，故下一輪即生效。
		if (WritePermCfg is not null) {
			WritePermCfg(Norm);
			OnPropertyChanged(nameof(PermDisplay));
			AddInfo(Todo.I18n($"權限已切換：{PermText(Norm)}"));
			return NIL;
		}
		if (AppCfg.Inst.Writable is null) {
			AddInfo(Todo.I18n("配置沒有可寫源：未能切換權限。"));
			return NIL;
		}
		AppCfg.Inst.SetNoSave(KeysAppCfg.PermMode, Norm);
		OnPropertyChanged(nameof(PermDisplay));
		Fire(SavePermAsync(default));
		AddInfo(Todo.I18n($"權限已切換：{PermText(Norm)}（已保存）"));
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

		// 3: 本輪的取消源。外部令牌與 Stop 都能中止它。
		// 記住本輪屬於哪個會話：跑完之前使用者可能已切走，收尾時不能去改別的會話的畫面。
		var TurnSessId = SessionId;
		using var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		_TurnCts = Cts;
		_TurnSessId = TurnSessId;
		var Sink = new ChatEvSink(this, TurnSessId);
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
			// 期間可能已經開了新的一輪（切會話後重新發送）：那時的 _TurnCts 是別人的，
			// 只有它還指向本輪時才清掉，否則 Stop 會突然失去目標。
			RunOnUi(() => {
				if (ReferenceEquals(_TurnCts, Cts)) {
					_TurnCts = null;
					_TurnSessId = "";
				}
				// 已經切到別的會話時，這些狀態屬於舊會話，不能拿來覆蓋新會話的畫面。
				if (SessionId == TurnSessId) {
					IsRunning = false;
					_Streaming = null;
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
			// 1: 分叉出「最後一條用戶訊息之前」的歷史。
			//    這樣新會話的日誌不會多出一條重複的輸入，模型看到的歷史也與當時一致。
			SessMeta NewMeta;
			if (_LastUserIdx > 0) {
				var FromEvId = _AppliedIds[_LastUserIdx - 1];
				NewMeta = await Agent.Fork(SrcId, FromEvId, Ct);
			}
			else {
				// 最後一條用戶訊息就是日誌的第一條：沒有「之前」可截。
				// 此時開一個空會話再重發；不能用 Fork(null)，那會複製全部歷史，等於沒有重生成。
				NewMeta = await Agent.CreateSess(null, null, Ct);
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
		}
		catch (OperationCanceledException) {
			// 切換會話或關閉視圖：正常結束，不改狀態列。
		}
		catch (Exception Ex) {
			RunOnUi(() => ReportErr(Ex.Message));
		}
		return NIL;
	}

	[Doc("當前這一輪的 TurnStart 事件 id；刪除整輪時用。")]
	str _CurTurnStartId = "";

	public partial void ApplyEv(SessEv Ev) {
		// 1: 去重。跟隨（回放＋實時）與本輪接收端都可能送同一條事件。
		if (!_Seen.Add(Ev.Id)) {
			return;
		}

		// 1.5: 軌跡頁需要「每一條事件」，包括不對話的 TurnStart／Usage／CfgChange。
		Trail.Add(new VmTrailItem {
			TimeText = MkTime(Ev.Ts),
			KindText = Ev.Type.ToString(),
			Summary = MkTrailSummary(Ev),
			Detail = Ev.Text ?? Ev.Result ?? Ev.ErrMsg ?? "",
		});

		// 2: 記下順序。重新生成要靠「最後一條用戶訊息之前」的 id 決定從哪裡分叉。
		_AppliedIds.Add(Ev.Id);
		if (Ev.Type == ESessEvType.UserMsg) {
			_LastUserIdx = _AppliedIds.Count - 1;
		}

		switch (Ev.Type) {
			case ESessEvType.TurnStart:
				_CurTurnStartId = Ev.Id;
				StatusText = Todo.I18n("生成中…");
				break;

			case ESessEvType.UserMsg:
				LastUserText = Ev.Text ?? "";
				AddItem(new VmChatUserItem {
					Text = Ev.Text ?? "",
					ImageCount = Ev.Attachments?.Count ?? 0,
					EvId = Ev.Id,
					TurnStartId = _CurTurnStartId,
					TimeText = MkTime(Ev.Ts),
				});
				break;

			case ESessEvType.AssistantMsg: {
				// 串流已經建好氣泡時就用它；沒有（例如歷史回放）就新建一個。
				var Bubble = _Streaming ?? new VmChatAssistantItem();
				// 不論是不是沿用串流氣泡，都要補上事件 id、輪次與時間；
				// 少了這些，底部操作列會沒有目標、時間也永遠是空的。
				Bubble.EvId = Ev.Id;
				Bubble.TurnStartId = _CurTurnStartId;
				Bubble.TimeText = MkTime(Ev.Ts);
				if (_Streaming is null) {
					AddItem(Bubble);
				}
				// 完整回覆優先：串流碎片可能少最後一段。
				if (!str.IsNullOrEmpty(Ev.Text)) {
					Bubble.Text = Ev.Text;
				}
				if (!str.IsNullOrEmpty(Ev.Thinking)) {
					Bubble.Thinking = Ev.Thinking;
				}
				Bubble.MarkStreamEnded();
				_Streaming = null;
				// 這一步完全沒有正文也沒有思考：不要留空氣泡，改成一行灰色提示。
				if (str.IsNullOrWhiteSpace(Bubble.Text) && str.IsNullOrWhiteSpace(Bubble.Thinking)) {
					Items.Remove(Bubble);
					AddInfo(Todo.I18n("（本步沒有文字回覆）"));
				}
				break;
			}

			case ESessEvType.ToolCall: {
				var Id = Ev.ToolCallId ?? "";
				var Card = new VmChatToolItem {
					ToolCallId = Id,
					Name = Ev.ToolName ?? "",
					ArgsJson = Ev.ArgsJson ?? "{}",
					StartedTs = Ev.Ts,
					// 過程行要按輪折疊, 工具行必須記住自己屬於哪一輪。
					TurnStartId = _CurTurnStartId,
				};
				_ToolCards[Id] = Card;
				AddItem(Card);
				break;
			}

			case ESessEvType.ToolResult: {
				var Id = Ev.ToolCallId ?? "";
				if (_ToolCards.TryGetValue(Id, out var Card)) {
					Card.SetResult(Ev.Result, Ev.IsError ?? false);
					// 耗時用事件時間算：卡片的生命週期就是這兩個事件的間隔。
					if (Card.StartedTs > 0 && Ev.Ts >= Card.StartedTs) {
						Card.ElapsedMs = Ev.Ts - Card.StartedTs;
					}
				}
				else {
					// 找不到對應的調用（日誌被截斷或來自舊格式）：仍然顯示結果，
					// 不要讓一條工具結果憑空消失。
					var Orphan = new VmChatToolItem {
						ToolCallId = Id,
						Name = Ev.ToolName ?? "",
						TurnStartId = _CurTurnStartId,
					};
					Orphan.SetResult(Ev.Result, Ev.IsError ?? false);
					AddItem(Orphan);
				}
				break;
			}

			case ESessEvType.Usage:
				// 用量歸到當前輪最後一條助手訊息：底部顯示「用量 … · 時間」。
				var LastAsst = Items.OfType<VmChatAssistantItem>().LastOrDefault();
				if (LastAsst is not null && Ev.InTokens is not null) {
					var K = (Ev.InTokens.Value + (Ev.OutTokens ?? 0)) / 1000.0;
					LastAsst.UsageText = K >= 1
						? Todo.I18n($"用量 {K:0.#}K tok")
						: Todo.I18n($"用量 {Ev.InTokens + (Ev.OutTokens ?? 0)} tok");
				}
				UsageText = Todo.I18n(
					$"用量：輸入 {Ev.InTokens?.ToString() ?? "?"}／輸出 {Ev.OutTokens?.ToString() ?? "?"}"
					+ (Ev.CacheHitTokens is null ? "" : $"／快取 {Ev.CacheHitTokens}")
				);
				break;

			case ESessEvType.TurnEnd:
				StatusText = StopText(Ev.StopReason);
				FoldTurnProcess();
				break;

			case ESessEvType.Err: {
				// 取消或中斷時，助手氣泡停在半途；先收尾，再顯示錯誤。
				if (_Streaming is not null) {
					_Streaming.MarkStreamEnded();
					_Streaming = null;
				}
				var Msg = Ev.ErrMsg ?? Ev.Text ?? "";
				if (!str.IsNullOrWhiteSpace(Msg)) {
					AddItem(new VmChatErrItem { Text = Msg });
					StatusText = Msg;
				}
				break;
			}

			case ESessEvType.Todo:
				// 待辦清單是覆蓋式：每次都換成最新一份，不做增量合併。
				ApplyTodos(Ev.TodoJson);
				break;

			case ESessEvType.Compact:
				// 明確告訴使用者「歷史被摘要取代了」，否則他會以為訊息不見了。
				AddItem(new VmChatInfoItem {
					Text = Todo.I18n($"上下文已壓縮（摘要 {Ev.Text?.Length ?? 0} 字）"),
				});
				break;

			case ESessEvType.Subagent: {
				// 子智能體只做「看得到」：名稱／狀態／提示詞摘要一行，不提供中斷。
				var Name = Ev.SubagentId ?? "子智能體";
				var State = Ev.SubagentState ?? "";
				var Summary = Ev.Text ?? "";
				AddItem(new VmChatInfoItem {
					Text = $"◈ {Name} · {State} {Summary}".Trim(),
				});
				break;
			}

			default:
				break;
		}
	}

	public partial void RunOnUi(Action Act) {
		// 所有改動都經過同一把鎖：UI 線程本來就是串行的，但在測試或無界面宿主裡
		// 可能有多條來源就地執行；不加鎖會讓 ObservableCollection 被同時改。
		void Locked() {
			lock (_UiLock) {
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
		_Streaming?.MarkStreamEnded();
		var Bubble = new VmChatAssistantItem {
			IsStreaming = true,
			// 串流氣泡也要記得自己屬於哪一輪，收尾時才有 TurnStart 可刪。
			TurnStartId = _CurTurnStartId,
		};
		_Streaming = Bubble;
		AddItem(Bubble);
	}

	public partial void OnAssistantText(str Delta) {
		EnsureStreaming().AppendText(Delta);
	}

	public partial void OnAssistantThinking(str Delta) {
		EnsureStreaming().AppendThinking(Delta);
	}

	public partial void OnAssistantEnd() {
		// 不把 _Streaming 清掉：串流結束後緊接著會來一條已提交的 AssistantMsg，
		// 那條要用同一個氣泡收尾。若這一輪根本沒有提交（取消／錯誤），
		// 由 Err 事件或下一輪的 AssistantStart 負責收掉，不會留下懸空引用。
		_Streaming?.MarkStreamEnded();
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
		if (_Streaming is not null) {
			return _Streaming;
		}
		var Bubble = new VmChatAssistantItem {
			IsStreaming = true,
			// 串流氣泡也要記得自己屬於哪一輪，收尾時才有 TurnStart 可刪。
			TurnStartId = _CurTurnStartId,
		};
		_Streaming = Bubble;
		AddItem(Bubble);
		return Bubble;
	}

	[Doc("新增一項並通知視圖滾動。")]
	[Doc("""
	一輪結束後把過程行收起來。

	*為何在 TurnEnd 才做*: 執行中要讓使用者看到每一步在跑; 結束後才需要
	「已工作 · N 步」這樣的摘要把人從過程裡拉回最終回答。
	""")]
	void FoldTurnProcess() {
		var Tid = _CurTurnStartId;
		if (str.IsNullOrEmpty(Tid)) {
			return;
		}
		if (Items.OfType<VmChatProcessItem>().Any(One => One.TurnStartId == Tid)) {
			return;
		}
		var Tools = Items.OfType<VmChatToolItem>()
			.Where(One => One.TurnStartId == Tid)
			.ToList();
		AppLog.Info($"FoldTurnProcess tid={Tid} tools={Tools.Count}");
		if (Tools.Count == 0) {
			return;
		}
		var Idx = Items.IndexOf(Tools[0]);
		if (Idx < 0) {
			return;
		}
		foreach (var One in Tools) {
			One.Collapsed = true;
		}
		Items.Insert(Idx, new VmChatProcessItem {
			TurnStartId = Tid,
			Label = Todo.I18n($"已工作 · {Tools.Count} 步"),
		});
		ItemsChanged?.Invoke();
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
			_FollowCts?.Cancel();
		}
		catch (ObjectDisposedException) {
			// 已經收尾：沒有可取消的跟隨。
		}
		_FollowCts?.Dispose();
		_FollowCts = null;
	}

	[Doc("從容器解析服務；容器未建立或未註冊時回 null。")]
	static T? TryGetSvc<T>() where T : class {
		try {
			return Di.SvcProvider.GetService<T>();
		}
		catch (Exception) {
			return null;
		}
	}

	[Doc("把事件時間戳轉成 HH:mm；時區跟隨本機。")]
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
}
