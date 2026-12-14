namespace Pryts.Test.Ui;

using System.Runtime.CompilerServices;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Client.Infra.Cfg;
using Pryts.Ui.Views.Main;
using Pryts.Ui.Views.SessionList;
using Tsinswreng.CsTreeTest;

// 實現文件：只放主窗體與會話清單用例的實現，聲明見 TestMainVm.cs。
public partial class TestUi {
	public partial void RegisterMainVm() {
		this.AddTestCase(nameof(MainVm_Load_PopulatesAndSelectsFirst), MainVm_Load_PopulatesAndSelectsFirst!);
		this.AddTestCase(nameof(MainVm_NewSession_AddsAndSelects), MainVm_NewSession_AddsAndSelects!);
		this.AddTestCase(nameof(MainVm_NotReady_ShowsNotReady), MainVm_NotReady_ShowsNotReady!);
		this.AddTestCase(nameof(MainVm_TogglePerm_UpdatesText), MainVm_TogglePerm_UpdatesText!);
		this.AddTestCase(nameof(SessionList_SelectSilently_DoesNotOpen), SessionList_SelectSilently_DoesNotOpen!);
		this.AddTestCase(nameof(MainVm_OnSessionSwitched_UpdatesSelection), MainVm_OnSessionSwitched_UpdatesSelection!);
		this.AddTestCase(nameof(SessionList_SelectById_ReloadsWhenMissing), SessionList_SelectById_ReloadsWhenMissing!);
		this.AddTestCase(nameof(SessionList_Delete_CurrentNotifies), SessionList_Delete_CurrentNotifies!);
		this.AddTestCase(nameof(SessionList_Delete_NonCurrentReloads), SessionList_Delete_NonCurrentReloads!);
		this.AddTestCase(nameof(MainVm_DeleteCurrent_SelectsNext), MainVm_DeleteCurrent_SelectsNext!);
		this.AddTestCase(nameof(MainVm_ModelNameAndId_UsesId), MainVm_ModelNameAndId_UsesId!);
	}

	public partial async Task<nil> MainVm_Load_PopulatesAndSelectsFirst(obj? O) {
		var T = Assert.IsTrue;

		// 1: 假存儲預置兩個會話。
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp/a", Title = "第一個" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp/b", Title = "第二個" });
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));

		// 2: 接上視圖層會用的兩個通知。
		str? Activated = null;
		var Changed = false;
		Vm.SessionActivated = Id => Activated = Id;
		Vm.SessionsChanged = () => Changed = true;

		await Vm.Load(CancellationToken.None);

		T(Vm.Sessions.Count == 2, $"應載入 2 個會話，實際 {Vm.Sessions.Count}");
		T(Vm.SelectedSession?.Id == "s1", $"應選中第一個，實際 {Vm.SelectedSession?.Id}");
		T(Activated == "s1", $"應通知對話區開啟 s1，實際 {Activated}");
		T(Changed, "應發出清單變更通知");
		T(Vm.StatusText.Contains("當前會話"), $"狀態列應顯示當前會話，實際：{Vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NewSession_AddsAndSelects(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Agent = new FakeAgentSvc(Store);
		var Vm = VmMain.Mk(Store, Agent);
		await Vm.Load(CancellationToken.None);
		Vm.Cwd = "/tmp/base";
		Vm.SelectedModel = "deepseek-chat";

		await Vm.NewSessionAsync(CancellationToken.None);

		T(Store.Metas.Count == 1, $"存儲應有 1 個會話，實際 {Store.Metas.Count}");
		T(Vm.Sessions.Count == 1, $"清單應有 1 個會話，實際 {Vm.Sessions.Count}");
		T(!str.IsNullOrWhiteSpace(Vm.SelectedSession?.Id), "應選中新建的會話");
		T(Agent.LastCwd == "/tmp/base", $"應使用應用儲存區作為工作目錄，實際 {Agent.LastCwd}");
		T(Agent.LastModel == "deepseek-chat", $"應帶上選中的模型，實際 {Agent.LastModel}");
		T(Vm.StatusText.Contains("已新建會話"), $"狀態列應說明已新建，實際：{Vm.StatusText}");
		return NIL;
	}

	public partial async Task<nil> MainVm_NotReady_ShowsNotReady(obj? O) {
		var T = Assert.IsTrue;
		var Vm = VmMain.Mk(null, null);

		T(!Vm.IsReady, "沒有服務時不該宣稱就緒");
		T(Vm.StatusText.Contains("未就緒"), $"狀態列應顯示未就緒，實際：{Vm.StatusText}");

		// 沒有存儲時 Load 應是空操作，不得拋出。
		await Vm.Load(CancellationToken.None);
		T(Vm.Sessions.Count == 0, "不該憑空生成會話");
		return NIL;
	}

	public partial Task<nil> MainVm_TogglePerm_UpdatesText(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));
		var Before = Vm.IsReadOnly;

		Vm.TogglePerm();

		T(Vm.IsReadOnly != Before, "權限模式應被翻轉");
		T(Vm.PermText.Contains(Vm.IsReadOnly ? "只讀" : "完全"), $"顯示文字應跟著變，實際：{Vm.PermText}");
		return Task.FromResult<nil>(NIL);
	}

	public partial async Task<nil> MainVm_OnSessionSwitched_UpdatesSelection(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));
		await Vm.Load(CancellationToken.None);

		str? Activated = null;
		var Changed = false;
		Vm.SessionActivated = Id => Activated = Id;
		Vm.SessionsChanged = () => Changed = true;

		Vm.OnSessionSwitched("s2");

		T(Vm.SelectedSession?.Id == "s2", $"應選中 s2，實際 {Vm.SelectedSession?.Id}");
		T(Changed, "應通知清單同步");
		T(Activated is null, "對話區已經切過去了，不該再回呼開啟");
		return NIL;
	}

	public partial Task<nil> SessionList_SelectById_ReloadsWhenMissing(obj? O) {
		var T = Assert.IsTrue;
		var Vm = VmSessionList.Mk();
		Vm.Sessions.Add(new SessMeta { Id = "s1" });
		var Opened = 0;
		var Reloaded = false;
		Vm.OnOpen = _ => Opened++;
		Vm.ReloadRequested = () => Reloaded = true;

		Vm.SelectById("s1");
		T(Vm.Selected?.Id == "s1", "應選中 s1");
		T(Opened == 0, "程式化選中不該回呼");
		T(!Reloaded, "找到時不該重載");

		Vm.SelectById("missing");
		T(Reloaded, "找不到時應要求重載");
		return Task.FromResult<nil>(NIL);
	}

	public partial async Task<nil> SessionList_Delete_CurrentNotifies(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		var Vm = VmSessionList.Mk();
		Vm.Store = Store;
		Vm.Sessions.Add(Store.Metas[0]);
		Vm.Sessions.Add(Store.Metas[1]);
		Vm.Selected = Store.Metas[1];
		str? Deleted = null;
		var Reloaded = false;
		Vm.SessionDeleted = Id => Deleted = Id;
		Vm.ReloadRequested = () => Reloaded = true;

		Vm.RequestDelete(Store.Metas[1]);
		T(Vm.IsConfirmingDelete, "應打開二次確認");
		T(Vm.DeleteConfirmText.Contains("s2"), $"確認文字應帶會話，實際：{Vm.DeleteConfirmText}");

		await Vm.ConfirmDeleteAsync(CancellationToken.None);

		T(Store.Metas.Count == 1, "存儲應刪掉一個會話");
		T(Deleted == "s2", $"刪除當前會話應通知主窗體，實際：{Deleted}");
		T(!Reloaded, "當前會話由主窗體接手切換，不該只重讀");
		T(!Vm.IsConfirmingDelete, "確認面板應收起");
		return NIL;
	}

	public partial async Task<nil> SessionList_Delete_NonCurrentReloads(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		var Vm = VmSessionList.Mk();
		Vm.Store = Store;
		Vm.Sessions.Add(Store.Metas[0]);
		Vm.Sessions.Add(Store.Metas[1]);
		Vm.Selected = Store.Metas[1];
		str? Deleted = null;
		var Reloaded = false;
		Vm.SessionDeleted = Id => Deleted = Id;
		Vm.ReloadRequested = () => Reloaded = true;

		Vm.RequestDelete(Store.Metas[0]);
		await Vm.ConfirmDeleteAsync(CancellationToken.None);

		T(Store.Metas.Count == 1, "存儲應刪掉一個會話");
		T(Deleted is null, "刪非當前會話不該通知切換");
		T(Reloaded, "應重讀清單");
		return NIL;
	}

	public partial async Task<nil> MainVm_DeleteCurrent_SelectsNext(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		Store.Metas.Add(new SessMeta { Id = "s1", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s2", Cwd = "/tmp" });
		Store.Metas.Add(new SessMeta { Id = "s3", Cwd = "/tmp" });
		var Vm = VmMain.Mk(Store, new FakeAgentSvc(Store));
		await Vm.Load(CancellationToken.None);
		Vm.ActivateSession(Store.Metas[0]);

		str? Activated = null;
		Vm.SessionActivated = Id => Activated = Id;
		await Vm.OnSessionDeletedAsync("s1", CancellationToken.None);

		T(Vm.SelectedSession?.Id == "s2", $"應選中下一個 s2，實際 {Vm.SelectedSession?.Id}");
		T(Activated == "s2", $"對話區應切到 s2，實際 {Activated}");
		return NIL;
	}

	public partial Task<nil> SessionList_SelectSilently_DoesNotOpen(obj? O) {
		var T = Assert.IsTrue;
		var Vm = VmSessionList.Mk();
		var First = new SessMeta { Id = "s1", Title = "第一個" };
		var Second = new SessMeta { Id = "s2", Title = "第二個" };
		Vm.Sessions.Add(First);
		Vm.Sessions.Add(Second);

		SessMeta? Opened = null;
		Vm.OnOpen = Meta => Opened = Meta;

		// 1: 程式化選中不應回呼。
		Vm.SelectSilently("s1");
		T(Vm.Selected?.Id == "s1", $"應選中 s1，實際 {Vm.Selected?.Id}");
		T(Opened is null, "程式化選中不該觸發開啟回呼");

		// 2: 使用者選中（直接設屬性）才回呼。
		Vm.Selected = Second;
		T(Opened?.Id == "s2", $"使用者選中應觸發回呼，實際 {Opened?.Id}");
		return Task.FromResult<nil>(NIL);
	}
	public partial async Task<nil> MainVm_ModelNameAndId_UsesId(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Agent = new FakeAgentSvc(Store);
		var Vm = VmMain.Mk(Store, Agent);
		Vm.Cwd = "/tmp/model-test";
		Vm.Models.Clear();
		var Entry = new ModelEntry { Id = "model-id-1", Name = "Display Name" };
		Vm.Models.Add(Entry);
		Vm.SelectedModelEntry = Entry;

		T(Vm.SelectedModel == "model-id-1", $"選中值應取 Id，實際：{Vm.SelectedModel}");
		T(Vm.SelectedModelEntry?.Name == "Display Name", "下拉應保留 Name");

		await Vm.NewSessionAsync(CancellationToken.None);
		T(Agent.LastModel == "model-id-1", $"請求應帶 Id，實際：{Agent.LastModel}");
		T(Store.Metas.Count == 1 && Store.Metas[0].Model == "model-id-1", "會話中繼資料應存 Id");
		return NIL;
	}
}

[Doc("內存版會話存儲；只實作 ViewModel 會用到的 List／Create。")]
public sealed class FakeSessionStore : ISessionStore {
	[Doc("全部會話。")]
	public List<SessMeta> Metas {get;} = [];

	[Doc("按 id 的事件日誌；本組測試不驗日誌。")]
	public Dictionary<str, List<SessEv>> Evs {get;} = new(StringComparer.Ordinal);

	public Task<SessMeta> Create(SessMeta Meta, CT Ct) {
		if (str.IsNullOrWhiteSpace(Meta.Id)) {
			Meta.Id = Guid.NewGuid().ToString("N");
		}
		Metas.Add(Meta);
		return Task.FromResult(Meta);
	}

	public Task<IList<SessMeta>> List(CT Ct) {
		return Task.FromResult<IList<SessMeta>>(Metas.ToList());
	}

	public Task<SessMeta?> Get(str SessId, CT Ct) {
		return Task.FromResult(Metas.FirstOrDefault(One => One.Id == SessId));
	}

	public Task Delete(str SessId, CT Ct) {
		Metas.RemoveAll(One => One.Id == SessId);
		Evs.Remove(SessId);
		return Task.CompletedTask;
	}

	public Task UpdateMeta(SessMeta Meta, CT Ct) {
		var Index = Metas.FindIndex(One => One.Id == Meta.Id);
		if (Index >= 0) {
			Metas[Index] = Meta;
		}
		return Task.CompletedTask;
	}

	public Task Append(str SessId, SessEv Ev, CT Ct) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			List = [];
			Evs[SessId] = List;
		}
		List.Add(Ev);
		return Task.CompletedTask;
	}

	public Task<IList<AttachmentRef>> AppendAttachments(
		str SessId
		,IList<ImgIn> Images
		,CT Ct
	) {
		var R = new List<AttachmentRef>(Images.Count);
		for (var i = 0; i < Images.Count; i++) {
			R.Add(new AttachmentRef {
				Id = $"att-{i}",
				MediaType = Images[i].MediaType,
				RelPath = $"attachments/att-{i}",
				SizeBytes = 0,
			});
		}
		return Task.FromResult<IList<AttachmentRef>>(R);
	}

	public Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct) {
		throw new FileNotFoundException(Ref.RelPath);
	}

	public async IAsyncEnumerable<SessEv> Read(
		str SessId
		,[EnumeratorCancellation] CT Ct
	) {
		if (!Evs.TryGetValue(SessId, out var List)) {
			yield break;
		}
		foreach (var Ev in List) {
			await Task.Yield();
			yield return Ev;
		}
	}
}

[Doc("假會話服務；記下 CreateSess 的參數供斷言。")]
public sealed class FakeAgentSvc : IAgentSvc {
	[Doc("建立會話時用的存儲。")]
	public FakeSessionStore Store {get;set;}

	[Doc("最近一次 CreateSess 的工作目錄。")]
	public str LastCwd {get;set;} = "";

	[Doc("最近一次 CreateSess 的模型。")]
	public str? LastModel {get;set;}

	public FakeAgentSvc(FakeSessionStore Store) {
		this.Store = Store;
	}

	public Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		LastCwd = Cwd ?? "";
		LastModel = Model;
		return Store.Create(new SessMeta {
			Cwd = Cwd ?? "",
			Model = Model,
			Title = "",
		}, Ct);
	}

	public Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		return Task.FromResult("end_turn");
	}

	public void Cancel(str SessId) {
	}

	public Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		var Parent = Store.Metas.FirstOrDefault(One => One.Id == SessId)
			?? throw new InvalidOperationException($"Session `{SessId}` was not found.");
		return Store.Create(new SessMeta {
			Cwd = Parent.Cwd,
			Model = Parent.Model,
			Title = Parent.Title,
			ParentId = Parent.Id,
		}, Ct);
	}

	public IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct) {
		return Store.Read(SessId, Ct);
	}


}
