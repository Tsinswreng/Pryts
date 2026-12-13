namespace Pryts.Ui.Views.SessionList;

using System.Collections.ObjectModel;
using Pryts.Core.Infra;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

[Doc("""
左側會話清單的 ViewModel。

*職責*：只持有「要顯示的清單」與「選中項」，並在選中項變動時回呼外部。
它不知道點擊後要開哪個視圖，也不知道會話從哪裡來；資料由 `VmMain` 推進來。

*為何不用 `ISessionStore`*：清單是純展示；若它自己去讀存儲，
重新整理與「新建後選中」的時機會與主窗體不同步。共用一份由主窗體維護的集合最省事。
""")]
public partial class VmSessionList : AppVmBase, IMk<VmSessionList> {
	[Doc("供 `Mk()` 使用的無參構造器；`Mk()` 會呼叫 `Init()`。")]
	protected partial VmSessionList();

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它。")]
	public static partial VmSessionList Mk();

	[Doc("要顯示的會話；由主窗體推入，與主窗體共用同一個集合實例。")]
	public ObservableCollection<SessMeta> Sessions {
		get;
		set { SetProperty(ref field, value); }
	} = [];

	[Doc("選中的會話；變動時回呼 `OnOpen`。")]
	public SessMeta? Selected {
		get;
		set {
			if (SetProperty(ref field, value) && value is not null && !_SuppressOpen) {
				OnOpen?.Invoke(value);
			}
		}
	}

	[Doc("選中會話時的回呼；由主窗體設定，參數是選中的會話。")]
	public Action<SessMeta>? OnOpen {get;set;}

	[Doc("清單需要重新載入時的回呼；由主窗體接到 `VmMain.Reload`。")]
	public Action? ReloadRequested {get;set;}

	[Doc("清單上方的說明文字，例如「共 N 個會話」。")]
	public str StatusText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("尚無會話");

	[Doc("為真時 `Selected` 的 setter 不回呼 `OnOpen`；供程式化選中用，避免重入。")]
	bool _SuppressOpen;

	[Doc($$"""
	程式化選中指定會話，不觸發 `{{nameof(OnOpen)}}`。
	#Prm[{{nameof(SessId)}}][會話 id；不在清單裡時不動。]
	""")]
	public partial void SelectSilently(str SessId);

	[Doc($$"""
	按 id 選中會話；找不到時要求主窗體重新載入清單。
	*為何要重新載入*: 重新生成／fork 可能切到一個尚未出現在清單裡的新會話，
	只改選中項會落空。
	#Prm[{{nameof(SessId)}}][會話 id。]
	""")]
	public partial void SelectById(str SessId);
}
