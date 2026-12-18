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

*版面*：根容器是兩欄的 `Grid`：左邊放會話清單，右邊放主區；
側邊欄可收合，收合後寬度為 0，主區自動填滿剩餘空間。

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

	[Doc("根容器：側邊欄／主區兩欄。")]
	public Grid Root = new();

	[Doc("側邊欄那一欄；「折疊」按鈕會把寬度在 0 與 300 之間切換。")]
	public ColumnDefinition? _SidebarCol;

	[Doc("側欄與主區之間的拖動分隔條那一欄。")]
	public ColumnDefinition? _SplitterCol;

	[Doc("垂直分隔條；折疊時隱藏。")]
	public GridSplitter? _SidebarSplitter;

	[Doc("收合後在標題列最左出現的「展開側欄」按鈕。")]
	public Button? _BtnExpandSidebar;

	[Doc("自繪標題欄的容器；高度是 AppTheme.TitleBarHeight。")]
	public Grid? _TitleBar;

	[Doc("標題欄中間的拖曳區；按下拖動視窗、雙擊最大化／還原。")]
	public Border? _TitleDrag;

	[Doc("標題欄右側的三顆視窗按鈕容器；單視圖生命週期沒有視窗時隱藏。")]
	public StackPanel? _WindowButtons;

	[Doc("最小化按鈕。")]
	public Button? _BtnMinimize;

	[Doc("最大化／還原按鈕；圖標會隨視窗狀態改變。")]
	public Button? _BtnMaximize;

	[Doc("關閉按鈕；hover 紅底。")]
	public Button? _BtnClose;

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

	[Doc("建立側邊欄：logo、新建會話、導航、會話清單。")]
	public partial Control MkSidebar(VmMain Vm);

	[Doc("設定側邊欄收合狀態；同時更新欄寬與展開按鈕。")]
	private partial void SetSidebarCollapsed(bool Collapsed);

	[Doc("建立主區：標題列、頁籤、對話區、狀態列。")]
	public partial Control MkMainColumn(VmMain Vm);

	[Doc("建立主區標題列與右側狀態膠囊。")]
	public partial Control MkHeader(VmMain Vm);

	[Doc("建立自繪標題欄：左側應用名與展開側欄、中間拖曳區、右側三顆視窗按鈕。")]
	public partial Control MkTitleBar(VmMain Vm);

	[Doc("建立一顆方形視窗按鈕；關閉鈕 hover 紅底，其餘用統一 hover 底色。純圖標按鈕必須帶懸浮提示。")]
	public partial Button MkWindowButton(str Glyph, Action Do, bool IsClose, str Tip);

	[Doc("最大化／還原當前視窗；沒有視窗（單視圖）時是空操作。")]
	public partial void ToggleMaximize();

	[Doc("取當前視窗；單視圖生命週期回 null。")]
	public partial Window? MkTopLevelWindow();

	[Doc("依當前視窗狀態更新最大化按鈕的圖標。")]
	public partial void UpdateMaximizeGlyph();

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

	[Doc($$"""
	開系統資料夾選擇器，回選中目錄的路徑。

	*回 null 的三種情況*: 使用者取消、環境不支援（無 TopLevel）、
	選中項取不出本地路徑——三種都不是錯誤，呼叫方靜默收場。
	本方法就是 {{nameof(VmMain)}}.{{nameof(VmMain.PickFolderAsync)}} 的系統實現，
	注入給 Vm 用；抽出來是為了讓「開選擇器」這步可被單獨審視。
	""")]
	public partial Task<str?> PickFolderWithDialogAsync();

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmMain Vm);

	[Doc("生命週期回調：控件樹建好之後啟動首次載入。")]
	protected override partial void OnAfterInitialized();

	[Doc("樣式類名常量。")]
	public static partial class Cls {
		[Doc("頂欄按鈕的類名。")]
		public const str BarBtn = nameof(BarBtn);
	}

}
