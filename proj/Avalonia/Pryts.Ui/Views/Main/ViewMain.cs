namespace Pryts.Ui.Views.Main;

using Avalonia.Controls;
using Avalonia.Markup.Declarative;
using Avalonia.Styling;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.SessionList;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
主窗體：頂欄、左側會話清單、右側對話區、底部狀態列。

*版面*：根容器是縱向的 `StackGrid`，三列分別是頂欄（Auto）、內容（*）、狀態列（Auto）。
內容區是兩維的 `Grid`：左邊固定寬度放會話清單，右邊放對話區。

*為何頂欄用 `Grid` 而不是 `StackGrid`*：`StackGrid` 的每一列都是 Auto，
中間需要一條 `*` 把左右兩組按鈕推開；`Grid` 才能表達這件事。

*按鈕無縫*：全域樣式（`AppTheme`）已把按鈕的圓角歸零、對齊設為 Stretch；
頂欄各按鈕之間不設 Margin，故點擊判定不會出現不屬於任何按鈕的空隙。

*與對話區的接縫*：`ViewChat` 只暴露 `Vm.OpenSession(str)`，本視圖在選中會話時呼叫它，
不碰對話區內部的任何控件。

*待辦*：待辦只在對話區的可折疊面板顯示；主窗體不再重複一份摘要。
""")]
public partial class ViewMain : AppViewBase<VmMain> {
	[Doc("唯一的無參構造器。")]
	public partial ViewMain();

	[Doc("根容器：圖標欄／側邊欄／主區。")]
	public Grid Root = new();

	[Doc("側邊欄那一欄；「折疊」按鈕會把寬度在 0 與 300 之間切換。")]
	public ColumnDefinition? _SidebarCol;

	[Doc("左側會話清單子視圖。")]
	public ViewSessionList? _ViewSessions;

	[Doc("右側對話區子視圖；切換會話時呼叫它的 `Vm.OpenSession`。")]
	public ViewChat? _ViewChat;

	[Doc("「新建會話」按鈕。")]
	public Button? _BtnNewSession;

	[Doc("模型下拉。")]
	public ComboBox? _CmbModel;

	[Doc("權限模式切換按鈕；文字綁定 `VmMain.PermText`。")]
	public Button? _BtnPerm;

	[Doc("開啟設定面板的按鈕。")]
	public Button? _BtnSettings;

	[Doc("底部狀態列文字。")]
	public TextBlock? _TxtStatus;

	[Doc("建立最左圖標欄。")]
	public partial Control MkRail(VmMain Vm);

	[Doc("建立側邊欄：logo、新建會話、導航、會話清單。")]
	public partial Control MkSidebar(VmMain Vm);

	[Doc("建立主區：標題列、頁籤、對話區、狀態列。")]
	public partial Control MkMainColumn(VmMain Vm);

	[Doc("建立主區標題列與右側狀態膠囊。")]
	public partial Control MkHeader(VmMain Vm);

	[Doc("建立「對話／軌跡」頁籤列。")]
	public partial Control MkTabs(VmMain Vm);

	[Doc("建立底部狀態列。")]
	public partial Control MkBottomStatus(VmMain Vm);

	[Doc("建立頂欄。")]
	public partial Control MkTopBar(VmMain Vm);

	[Doc("建立內容區（左清單、右對話）。")]
	public partial Control MkContent(VmMain Vm);

	[Doc("建立底部狀態列。")]
	public partial Control MkStatusBar(VmMain Vm);

	[Doc("把 `VmMain.Sessions` 同步到左側清單，並保持選中項。")]
	public partial void SyncSessions();

	[Doc("開啟設定視窗。")]
	public partial void OpenSettings();

	[Doc("開啟子智能體配額對話框。")]
	public partial void OpenQuotaDialog();

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmMain Vm);

	[Doc("生命週期回調：控件樹建好之後啟動首次載入。")]
	protected override partial void OnAfterInitialized();

	[Doc("樣式類名常量。")]
	public static partial class Cls {
		[Doc("頂欄按鈕的類名。")]
		public const str BarBtn = nameof(BarBtn);
	}

	[Doc("軌跡列表一行用的摘要。")]
	private static partial str MkTrailSnippet(VmChatItem Item);

	[Doc("軌跡右側詳情。")]
	private static partial str MkTrailDetail(VmChatItem Item);
}
