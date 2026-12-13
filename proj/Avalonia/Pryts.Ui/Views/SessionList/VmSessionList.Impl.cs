namespace Pryts.Ui.Views.SessionList;

using Pryts.Core.Session;

// 實現文件：只放 VmSessionList 的函數實現，聲明見 VmSessionList.cs。
public partial class VmSessionList {
	protected partial VmSessionList() {
		// 集合增刪時通知空狀態；否則 IsEmpty 只會在初次綁定時算一次。
		Sessions.CollectionChanged += (_, _) => {
			OnPropertyChanged(nameof(HasSessions));
			OnPropertyChanged(nameof(IsEmpty));
		};
	}

	public static partial VmSessionList Mk() {
		var Vm = new VmSessionList();
		Vm.Init();
		return Vm;
	}

	public partial void SelectSilently(str SessId) {
		var Meta = Sessions.FirstOrDefault(One => One.Id == SessId);
		if (Meta is null) {
			return;
		}

		_SuppressOpen = true;
		try {
			Selected = Meta;
		} finally {
			_SuppressOpen = false;
		}
	}

	public partial void SelectById(str SessId) {
		if (str.IsNullOrWhiteSpace(SessId)) {
			return;
		}
		if (Sessions.Any(One => One.Id == SessId)) {
			SelectSilently(SessId);
			return;
		}

		// 新會話還沒進清單（fork／重新生成剛建立）：請主窗體重讀一次。
		ReloadRequested?.Invoke();
	}

	public partial void RequestDelete(SessMeta Meta) {
		if (Meta is null || str.IsNullOrWhiteSpace(Meta.Id)) {
			return;
		}
		PendingDelete = Meta;
	}

	public partial void CancelDelete() {
		PendingDelete = null;
	}

	public partial void ConfirmDelete() {
		Fire(ConfirmDeleteAsync(default));
	}

	public partial async Task<nil> ConfirmDeleteAsync(CT Ct) {
		var Meta = PendingDelete;
		if (Meta is null) {
			return NIL;
		}
		if (Store is null) {
			StatusText = Todo.I18n("未就緒：會話存儲尚未註冊");
			PendingDelete = null;
			return NIL;
		}

		// 1: 先收起面板，避免重複點擊；失敗時再把原因寫到狀態列。
		PendingDelete = null;
		try {
			await Store.Delete(Meta.Id, Ct);
			StatusText = Todo.I18n($"已刪除會話：{TitleOf(Meta)}");

			// 2: 刪的是當前會話就通知主窗體換下一個；否則只要重讀清單。
			if (Selected?.Id == Meta.Id) {
				SessionDeleted?.Invoke(Meta.Id);
			} else {
				ReloadRequested?.Invoke();
			}
		} catch (Exception ex) {
			StatusText = Todo.I18n($"刪除失敗：{ex.Message}");
		}
		return NIL;
	}

	private static partial str TitleOf(SessMeta Meta) {
		return str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
	}
}
