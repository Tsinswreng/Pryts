namespace Pryts.Ui.Views.Main;

using Microsoft.Extensions.DependencyInjection;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Session;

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

	public partial void TogglePerm() {
		IsReadOnly = !IsReadOnly;
		StatusText = PermText;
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
		SessionActivated?.Invoke(Meta.Id);

		// 選中會話時順便刷新待辦摘要。這裡是同步命令，故用 Fire 啟動非同步讀取。
		Fire(LoadTodoAsync(Meta.Id, default));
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
				await LoadTodoAsync(Current.Id, Ct);
				return NIL;
			}
			if (Sessions.Count > 0) {
				ActivateSession(Sessions[0]);
				await LoadTodoAsync(Sessions[0].Id, Ct);
			} else {
				SelectedSession = null;
				TodoText = "";
				StatusText = Todo.I18n("尚無會話");
			}
			return NIL;
		} catch (Exception Ex) {
			HandleErr(Ex);
			return NIL;
		}
	}

	public partial async Task<nil> LoadTodoAsync(str SessId, CT Ct) {
		if (Store is null || str.IsNullOrWhiteSpace(SessId)) {
			TodoText = "";
			return NIL;
		}

		try {
			// 待辦事件只追加；最後一條的 Text 就是當前清單摘要。
			var Last = "";
			await foreach (var Ev in Store.Read(SessId, Ct)) {
				if (Ev.Type == ESessEvType.Todo && !str.IsNullOrWhiteSpace(Ev.Text)) {
					Last = Ev.Text!;
				}
			}
			TodoText = Last;
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			// 讀日誌失敗不該讓整個主窗體報錯；清空摘要，狀態列仍可用。
			TodoText = "";
		}
		return NIL;
	}

	public partial async Task<nil> NewSessionAsync(CT Ct) {
		if (Agent is null) {
			StatusText = Todo.I18n("未就緒：會話服務尚未註冊");
			return NIL;
		}

		try {
			// 1: 用配置的工作目錄與當前選中的模型建立會話；時間與 id 由存儲層補。
			var Meta = await Agent.CreateSess(ResolveCwd(), SelectedModel, Ct);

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
		// 1: 模型候選。配置裡的模型優先，且一定要出現在下拉裡。
		foreach (var Name in DefaultModelNames) {
			if (!Models.Contains(Name, StringComparer.Ordinal)) {
				Models.Add(Name);
			}
		}
		var ConfiguredModel = AppCfg.Inst.Get(KeysAppCfg.Model);
		if (!str.IsNullOrWhiteSpace(ConfiguredModel)
			&& !Models.Contains(ConfiguredModel, StringComparer.Ordinal)) {
			Models.Add(ConfiguredModel);
		}
		SelectedModel = str.IsNullOrWhiteSpace(ConfiguredModel)
			? Models.FirstOrDefault()
			: ConfiguredModel;

		// 2: 權限模式。配置只認 `full`／`readonly`，其他值退回完全權限。
		var Mode = AppCfg.Inst.Get(KeysAppCfg.PermMode);
		IsReadOnly = string.Equals(Mode, PermReadOnly, StringComparison.OrdinalIgnoreCase);

		// 3: 工作目錄；空串表示由 ResolveCwd 在建立會話時再決定。
		Cwd = AppCfg.Inst.Get(KeysAppCfg.Cwd);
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
