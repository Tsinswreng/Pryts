namespace Pryts.Ui.Views.SessionList;

// 實現文件：只放 VmSessionList 的函數實現，聲明見 VmSessionList.cs。
public partial class VmSessionList {
	protected partial VmSessionList() {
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
}
