namespace Pryts.Ui.Views.Main;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Session;
using Pryts.Ui.Infra;

// 實現文件：只放 VmMain 的函數實現，聲明見 VmMain.cs。
public partial class VmMain {
	protected partial VmMain() {
		// 1: 先解析服務。容器可能尚未註冊（單獨預覽視圖、單元測試），
		//    取不到就留 null，狀態列顯示「未就緒」，不可讓構造器拋。
		Store = TryGetSvc<ISessionStore>();
		Agent = TryGetSvc<IAgentSvc>();

		// 2: 配置是靜態門面，即使尚未 Setup 也能取得鍵上的默認值。
		LoadCfg();
		StatusText = IsReady
			? Todo.I18n("就緒")
			: Todo.I18n("未就緒：會話服務尚未註冊");
	}

	public partial VmMain(ISessionStore Store, IAgentSvc Agent) : this() {
		this.Store = Store;
		this.Agent = Agent;
		StatusText = Todo.I18n("就緒");
		Init();
	}

	public static partial VmMain Mk() {
		var Vm = new VmMain();
		Vm.Init();
		return Vm;
	}

	public static partial VmMain Mk(ISessionStore? Store, IAgentSvc? Agent) {
		var Vm = new VmMain();
		Vm.Store = Store;
		Vm.Agent = Agent;
		Vm.StatusText = Vm.IsReady
			? Todo.I18n("就緒")
			: Todo.I18n("未就緒：會話服務尚未註冊");
		Vm.Init();
		return Vm;
	}

	public partial void Reload() {
		Fire(Load(default));
	}

	public partial void NewSession() {
		Fire(NewSessionAsync(default));
	}

	public partial void NewSessionAt(str Cwd) {
		Fire(NewSessionAtAsync(Cwd, default));
	}

	public partial void ForkSession(SessMeta Meta) {
		Fire(ForkSessionAsync(Meta, default));
	}

	private partial async Task<nil> ForkSessionAsync(SessMeta Meta, CT Ct) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			StatusText = Todo.I18n("分叉失敗：沒有選中會話");
			return NIL;
		}
		if (Agent is null) {
			StatusText = Todo.I18n("分叉失敗：會話服務尚未註冊");
			return NIL;
		}
		try {
			var New = await Agent.Fork(Meta.Id, null, Ct);
			StatusText = Todo.I18n($"已分叉會話：{TitleOf(Meta)}");
			await Load(Ct);
			var Target = Sessions.FirstOrDefault(One => One.Id == New.Id);
			if (Target is not null) {
				ActivateSession(Target);
			} else {
				_PendingSelectId = New.Id;
				Reload();
			}
		} catch (Exception Ex) {
			StatusText = Todo.I18n($"分叉失敗：{Ex.Message}");
		}
		return NIL;
	}

	public partial void TogglePerm() {
		IsReadOnly = !IsReadOnly;
		StatusText = PermText;
	}

	[Doc("清單重讀後，若有等待中的會話 id 就選中它；找不到就丟棄。回傳是否套用了。")]
	private partial bool TryApplyPendingSelection() {
		if (str.IsNullOrWhiteSpace(_PendingSelectId)) {
			return false;
		}

		var Meta = Sessions.FirstOrDefault(One => One.Id == _PendingSelectId);
		_PendingSelectId = "";
		if (Meta is null) {
			return false;
		}
		SelectedSession = Meta;
		Cwd = str.IsNullOrWhiteSpace(Meta.Cwd) ? Cwd : Meta.Cwd;
		StatusText = Todo.I18n($"當前會話：{TitleOf(Meta)}");
		SessionsChanged?.Invoke();
		return true;
	}

	public partial void RefreshCfg() {
		LoadCfg();
		StatusText = IsReady
			? Todo.I18n("設定已更新")
			: Todo.I18n("未就緒：會話服務尚未註冊");
	}

	public partial void ActivateSession(SessMeta Meta) {
		SelectedSession = Meta;
		Cwd = str.IsNullOrWhiteSpace(Meta.Cwd) ? Cwd : Meta.Cwd;
		StatusText = Todo.I18n($"當前會話：{TitleOf(Meta)}");
		// 同步左側清單的選中項；否則程式化選中（載入、新建）只改 Vm、不動 ListBox。
		SessionsChanged?.Invoke();
		SessionActivated?.Invoke(Meta.Id);
	}

	public partial async Task<nil> Load(CT Ct) {
		if (Store is null) {
			StatusText = Todo.I18n("未就緒：會話存儲尚未註冊");
			return NIL;
		}

		try {
			// 1: 讀清單。存儲本身是非同步的，故這裡直接 await；
			//    Avalonia 的 UI 線程有同步上下文，續體會回到 UI 線程，集合更新是安全的。
			var List = await Store.List(Ct);

			// 2: 整批替換。先清再填，避免舊會話與新清單交錯。
			Sessions.Clear();
			foreach (var Meta in List) {
				Sessions.Add(Meta);
			}
			SessionsChanged?.Invoke();

			// 3: 選中項若已不存在就退回第一個；一個會話都沒有時清空狀態。
			var Current = SelectedSession is null
				? null
				: Sessions.FirstOrDefault(One => One.Id == SelectedSession.Id);
			if (Current is not null) {
				StatusText = Todo.I18n($"已載入 {Sessions.Count} 個會話");
				TryApplyPendingSelection();
				return NIL;
			}

			// 有待選中的新會話時先套用它，避免先自動選第一個、再被覆蓋。
			if (TryApplyPendingSelection()) {
				// 刪除當前會話後，清單已重讀；這時才把對話區切到下一個。
				if (_ActivateAfterDelete) {
					_ActivateAfterDelete = false;
					if (SelectedSession is not null) {
						SessionActivated?.Invoke(SelectedSession.Id);
					}
				}
				return NIL;
			}
			if (Sessions.Count > 0) {
				ActivateSession(Sessions[0]);
			} else {
				SelectedSession = null;
				StatusText = Todo.I18n("尚無會話");
			}
			return NIL;
		} catch (Exception Ex) {
			HandleErr(Ex);
			return NIL;
		}
	}

	public partial void OnSessionSwitched(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}

		// 1: 已在清單裡：只換選中項，不觸發 `SessionActivated`（對話區已經切過去了，
		//    再呼叫一次會變成兩邊互相打開）。
		var Meta = Sessions.FirstOrDefault(One => One.Id == SessId);
		if (Meta is not null) {
			SelectedSession = Meta;
			Cwd = str.IsNullOrWhiteSpace(Meta.Cwd) ? Cwd : Meta.Cwd;
			StatusText = Todo.I18n($"當前會話：{TitleOf(Meta)}");
			SessionsChanged?.Invoke();
			return;
		}

		// 2: 新會話還沒進清單（fork／重新生成剛建立）：記下 id，重讀後再選。
		_PendingSelectId = SessId;
		Reload();
	}

	public partial void OnSessionDeleted(str SessId) {
		Fire(OnSessionDeletedAsync(SessId, default));
	}

	public partial async Task<nil> OnSessionDeletedAsync(str SessId, CT Ct) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return NIL;
		}

		// 1: 以舊清單決定「下一個」；刪掉最後一個就回到開頭。
		var Index = -1;
		for (var I = 0; I < Sessions.Count; I++) {
			if (Sessions[I].Id == SessId) {
				Index = I;
				break;
			}
		}
		var Next = Index >= 0 && Sessions.Count > 1
			? Sessions[(Index + 1) % Sessions.Count]
			: null;

		// 2: 清掉選中項，重讀後由 pending 選中；再通知對話區開啟。
		_PendingSelectId = Next?.Id ?? "";
		_ActivateAfterDelete = Next is not null;
		SelectedSession = null;
		await Load(Ct);
		return NIL;
	}

	public partial async Task<nil> NewSessionAsync(CT Ct) {
		return await NewSessionAtAsync(null, Ct);
	}

	private partial async Task<nil> NewSessionAtAsync(str? Cwd, CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}

		try {
			// 1: 用配置的工作目錄與當前選中的模型建立會話；時間與 id 由存儲層補。
			var TargetCwd = str.IsNullOrWhiteSpace(Cwd) ? ResolveCwd() : Cwd;
			var Meta = await Agent.CreateSess(TargetCwd, SelectedModel, Ct);

			// 2: 重讀清單。存儲可能補齊標題或時間戳，直接用回傳值拼清單會與磁碟上的不一致。
			await Load(Ct);

			// 3: 選中新建的會話。`Load` 可能已經選了第一個，這裡再覆蓋一次。
			var Found = Sessions.FirstOrDefault(One => One.Id == Meta.Id);
			if (Found is not null) {
				ActivateSession(Found);
				StatusText = Todo.I18n($"已新建會話：{TitleOf(Found)}");
			}
			return NIL;
		} catch (Exception Ex) {
			HandleErr(Ex);
			return NIL;
		}
	}

	private partial void LoadCfg() {
		// 1: 模型候選只來自配置的模型目錄與當前模型, 不再寫死任何供應商名字。
		//    *顯示與請求分離*: 下拉顯示 Name, 但寫回配置與 SessMeta 一律用 Id;
		//    否則顯示名會變成供應商不認識的模型名。
		Models.Clear();
		foreach (var One in ModelCatalog.Parse(AppCfg.Inst.Get(KeysAppCfg.Models))) {
			if (str.IsNullOrWhiteSpace(One.Id) || Models.Any(x => str.Equals(x.Id, One.Id, StringComparison.Ordinal))) {
				continue;
			}
			Models.Add(new ModelEntry {
				Id = One.Id,
				Name = str.IsNullOrWhiteSpace(One.Name) ? One.Id : One.Name,
			});
		}
		var ConfiguredModel = AppCfg.Inst.Get(KeysAppCfg.Model);
		var Entry = Models.FirstOrDefault(x => str.Equals(x.Id, ConfiguredModel, StringComparison.Ordinal))
			?? Models.FirstOrDefault(x => str.Equals(x.Name, ConfiguredModel, StringComparison.Ordinal));
		if (!str.IsNullOrWhiteSpace(ConfiguredModel) && Entry is null) {
			// 舊配置或手動輸入的 id 不在目錄裡: 保留成一個條目, 但值仍是 id。
			Entry = new ModelEntry { Id = ConfiguredModel, Name = ConfiguredModel };
			Models.Add(Entry);
		}
		SelectedModelEntry = Entry ?? Models.FirstOrDefault();
		SelectedModel = SelectedModelEntry?.Id ?? "";
		if (SelectedModelEntry is not null) {
			OnPropertyChanged(nameof(SelectedModelEntry));
		}

		// 2: 權限模式。配置只認 `full`／`readonly`，其他值退回完全權限。
		var Mode = AppCfg.Inst.Get(KeysAppCfg.PermMode);
		IsReadOnly = string.Equals(Mode, PermReadOnly, StringComparison.OrdinalIgnoreCase);

		// 3: 工作目錄；空串表示由 ResolveCwd 在建立會話時再決定。
		Cwd = AppCfg.Inst.Get(KeysAppCfg.Cwd);
	}

	[Doc("把當前選中的模型寫進會話中繼資料; 失敗只記狀態列, 不影響界面。")]
	private partial async Task<nil> SaveSessModelAsync(SessMeta Meta, CT Ct) {
		if (Store is null) {
			return NIL;
		}
		try {
			await Store.UpdateMeta(Meta, Ct);
		} catch (Exception Ex) {
			HandleErr(Ex);
		}
		return NIL;
	}

	private static partial void WriteCfg<T>(Tsinswreng.CsKeyNode.IKeyNode<T> Key, T Value) {
		try {
			// 寫入只落可寫源；沒有可寫源時 `SetNoSave` 回 false，不拋。
			AppCfg.Inst.SetNoSave(Key, Value);
		} catch (Exception) {
			// 配置尚未 Setup 或存檔失敗不該讓 UI 命令崩掉；下一次保存還會再試。
		}
	}

	private partial str ResolveCwd() {
		if (!str.IsNullOrWhiteSpace(Cwd)) {
			return Cwd;
		}
		try {
			return Di.GetRSvc<I_GetBaseDir>().GetBaseDir();
		} catch (Exception) {
			return Environment.CurrentDirectory;
		}
	}

	private static partial str TitleOf(SessMeta Meta) {
		return str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
	}

	protected override partial void HandleErr(Exception Ex) {
		StatusText = Todo.I18n($"錯誤：{Ex.Message}");
	}

	[Doc("從全域容器取服務；未初始化或未註冊時回 null。")]
	static T? TryGetSvc<T>() where T : class {
		try {
			return Di.SvcProvider.GetService<T>();
		} catch (Exception) {
			return null;
		}
	}
}


public partial class VmMain {
	public partial str TitleText {
		get {
			return str.IsNullOrWhiteSpace(SelectedSession?.Title)
				? Todo.I18n("新對話")
				: SelectedSession!.Title;
		}
	}

	public partial str SubagentText => Todo.I18n("子智能體 0");

	public partial str JobText => Todo.I18n("▣ 0");

	public partial str QuotaText {
		get {
			var Limit = QuotaLimit <= 0 ? "∞" : QuotaLimit.ToString();
			return Todo.I18n($"配額 {QuotaUsed}/{Limit}");
		}
	}

	public partial bool IsChatTab => ActiveTab == "對話";

	public partial bool IsTrailTab => ActiveTab == "軌跡";

	public partial void SelectTab(str Name) {
		ActiveTab = Name;
	}
}


public partial class VmMain {
	[Doc("狀態列刷新是否正在跑；避免定時器與選中變更重疊。")]
	bool _StatsBusy;

	str _TurnStepsText = Todo.I18n("0 輪 0 步 · 0 tok/s");
	public partial str TurnStepsText => _TurnStepsText;

	str _UsageText = Todo.I18n("0 tok · 緩存命中 0%");
	public partial str UsageText => _UsageText;

	str _ContextText = "0%";
	public partial str ContextText => _ContextText;

	f64 _ContextPercent;
	public partial f64 ContextPercent => _ContextPercent;

	i32 _QuotaUsed;
	public partial i32 QuotaUsed => _QuotaUsed;

	i32 _QuotaLimit;
	public partial i32 QuotaLimit => _QuotaLimit;

	public partial void ToggleMore() {
		IsMoreOpen = !IsMoreOpen;
	}

	public partial void BeginQuotaEdit() {
		QuotaLimitDraft = QuotaLimit;
	}

	public partial void IncreaseQuotaDraft() {
		QuotaLimitDraft = Math.Min(999, QuotaLimitDraft + 1);
	}

	public partial void DecreaseQuotaDraft() {
		QuotaLimitDraft = Math.Max(0, QuotaLimitDraft - 1);
	}

	public partial void ConfirmQuota() {
		var Value = Math.Clamp(QuotaLimitDraft, 0, 999);
		try {
			if (AppCfg.Inst.Writable is null) {
				StatusText = Todo.I18n("未就緒：配置沒有可寫源，配額未保存");
				return;
			}
			AppCfg.Inst.SetNoSave(KeysAppCfg.SubagentMaxPerSess, Value);
			AppCfg.Inst.Save();
			_QuotaLimit = Value;
			QuotaLimitDraft = Value;
			OnPropertyChanged(nameof(QuotaText));
			StatusText = Todo.I18n($"配額已更新：{Value}");
			RefreshStats();
		} catch (Exception Ex) {
			StatusText = Todo.I18n($"配額保存失敗：{Ex.Message}");
		}
	}

	public partial void RefreshStats() {
		if (_StatsBusy) {
			return;
		}
		if (Store is null || SelectedSession is null) {
			_TurnStepsText = Todo.I18n("0 輪 0 步 · 0 tok/s");
			_UsageText = Todo.I18n("0 tok · 緩存命中 0%");
			_ContextText = "0%";
			_ContextPercent = 0;
			NotifyMetrics();
			return;
		}
		_StatsBusy = true;
		Fire(RefreshStatsAsync(default));
	}

	private partial async Task<nil> RefreshStatsAsync(CT Ct) {
		try {
			var Sess = SelectedSession;
			if (Store is null || Sess is null) {
				return NIL;
			}
			var TurnCount = 0;
			var StepCount = 0;
			var InTokens = 0L;
			var OutTokens = 0L;
			var CacheTokens = 0L;
			var LastIn = 0L;
			var FirstTs = 0L;
			var LastTs = 0L;

			await foreach (var Ev in Store.Read(Sess.Id, Ct)) {
				if (FirstTs == 0) {
					FirstTs = Ev.Ts;
				}
				LastTs = Ev.Ts;
				switch (Ev.Type) {
					case ESessEvType.TurnStart:
						TurnCount++;
						break;
					case ESessEvType.AssistantMsg:
						StepCount++;
						break;
					case ESessEvType.Usage:
						InTokens += Ev.InTokens ?? 0;
						OutTokens += Ev.OutTokens ?? 0;
						CacheTokens += Ev.CacheHitTokens ?? 0;
						LastIn = Ev.InTokens ?? LastIn;
						break;
				}
			}

			var Seconds = Math.Max(1.0, (LastTs - FirstTs) / 1000.0);
			var Tps = OutTokens / Seconds;
			_TurnStepsText = Todo.I18n($"{TurnCount} 輪 {StepCount} 步 · {Tps:0} tok/s");
			var CacheRate = InTokens > 0 ? CacheTokens * 100.0 / InTokens : 0;
			_UsageText = Todo.I18n($"{FmtTokens(InTokens + OutTokens)} tok · 緩存命中 {CacheRate:0}%");
			var Pct = Math.Clamp(LastIn * 100.0 / AppTheme.ContextWindowTokens, 0, 100);
			_ContextPercent = Pct;
			_ContextText = $"{Pct:0}%";
			NotifyMetrics();

			_QuotaLimit = Math.Max(0, AppCfg.Inst.Get(KeysAppCfg.SubagentMaxPerSess));
			// 子智能體數量直接從已載入的清單數, 不再每五秒掃一次會話目錄。
			_QuotaUsed = Sessions.Count(M => string.Equals(M.ParentId, Sess.Id, StringComparison.Ordinal));
			OnPropertyChanged(nameof(QuotaText));
		} catch (OperationCanceledException) {
		} catch (Exception Ex) {
			AppLog.Warn($"Session stats refresh failed: {Ex.Message}");
		} finally {
			_StatsBusy = false;
		}
		return NIL;
	}

	void NotifyMetrics() {
		OnPropertyChanged(nameof(TurnStepsText));
		OnPropertyChanged(nameof(UsageText));
		OnPropertyChanged(nameof(ContextText));
		OnPropertyChanged(nameof(ContextPercent));
	}

	private static partial str FmtTokens(i64 N) {
		if (N >= 1_000_000_000) {
			return $"{N / 1_000_000_000.0:0.#}B";
		}
		if (N >= 1_000_000) {
			return $"{N / 1_000_000.0:0.#}M";
		}
		if (N >= 1_000) {
			return $"{N / 1_000.0:0.#}K";
		}
		return N.ToString();
	}
}
