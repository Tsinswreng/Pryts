namespace Pryts.Ui.Views.Main;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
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
				PendingSelectId = New.Id;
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
		if (str.IsNullOrWhiteSpace(PendingSelectId)) {
			return false;
		}

		var Meta = Sessions.FirstOrDefault(One => One.Id == PendingSelectId);
		PendingSelectId = "";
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
				if (ActivateAfterDelete) {
					ActivateAfterDelete = false;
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
		PendingSelectId = SessId;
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
		PendingSelectId = Next?.Id ?? "";
		ActivateAfterDelete = Next is not null;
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
			// 1: 決定工作目錄。指定了就用指定的；沒指定時看配置有沒有默認目錄。
			//    配置也沒有 → 彈資料夾選擇器讓使用者挑（新建工作區），
			//    不再退回 exe 目錄——把 bin\Debug 當工作區是部署錯，不是合理默認。
			var TargetCwd = str.IsNullOrWhiteSpace(Cwd) ? ResolveCwd() : Cwd;
			if (str.IsNullOrWhiteSpace(TargetCwd)) {
				var Picked = await PickFolder();
				if (Picked is null) {
					// 使用者取消或環境不支援選擇器：不算錯誤，甚麼都不建。
					return NIL;
				}
				TargetCwd = Picked;
			}

			// 2: 建會話；時間與 id 由存儲層補。
			var Meta = await Agent.CreateSess(TargetCwd, SelectedModel, Ct);

			// 3: 重讀清單。存儲可能補齊標題或時間戳，直接用回傳值拼清單會與磁碟上的不一致。
			await Load(Ct);

			// 4: 選中新建的會話。`Load` 可能已經選了第一個，這裡再覆蓋一次。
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

	public partial void NewWorkspace() {
		Fire(NewWorkspaceAsync(default));
	}

	private partial async Task<nil> NewWorkspaceAsync(CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}
		// 新建工作區＝選一個目錄＋把第一個會話建在裡面。
		// 選擇器回 null（取消／不支援）時靜默收場。
		var Picked = await PickFolder();
		if (Picked is null) {
			return NIL;
		}
		return await NewSessionAtAsync(Picked, Ct);
	}

	[Doc($$"""
	取資料夾選擇器的結果並做最低限度驗證。
	{{nameof(PickFolderAsync)}} 為 null（測試）時回 null——
	呼叫方把它當「環境不支援」處理。
	""")]
	async Task<str?> PickFolder() {
		var Picker = PickFolderAsync;
		if (Picker is null) {
			return null;
		}
		var Path = await Picker();
		if (str.IsNullOrWhiteSpace(Path)) {
			return null;
		}
		// 選出來的是目錄路徑；規整絕對路徑，讓側欄分組鍵穩定。
		return System.IO.Path.GetFullPath(Path.Trim());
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
		// 配置的默認工作目錄；沒有就回空串，由呼叫方彈資料夾選擇器。
		// 舊版曾退回應用儲存區（exe 目錄）——那會把 bin\Debug 變成工作區，
		// 每個新建會話的工具都在建置輸出裡跑，屬部署事故而非合理默認，已廢除。
		if (!str.IsNullOrWhiteSpace(Cwd)) {
			return Cwd;
		}
		return "";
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

	public partial str SubagentText => Todo.I18n($"子智能體 {SubagentCount}");

	public partial str JobText => Todo.I18n("▣ 0");

	public partial str QuotaText {
		get {
			var Limit = QuotaLimit <= 0 ? "∞" : QuotaLimit.ToString();
			return Todo.I18n($"配額 {QuotaUsed}/{Limit}");
		}
	}

	public partial bool IsChatTab => ActiveTab == ETab.Chat;

	public partial bool IsTrailTab => ActiveTab == ETab.Trail;

	public partial void SelectTab(ETab Tab) {
		ActiveTab = Tab;
	}
}


