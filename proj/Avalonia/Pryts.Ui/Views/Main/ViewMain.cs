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

*待辦*：底部狀態列左側有一個只讀的待辦摘要，內容由 `VmMain` 從會話日誌的最後一條
`Todo` 事件讀出；本視圖不做任何編輯，編輯仍由 `todo_write` 工具負責。
""")]
public partial class ViewMain : AppViewBase<VmMain> {
	[Doc("唯一的無參構造器。")]
	public partial ViewMain();

	[Doc("根容器：頂欄／內容／狀態列。")]
	public StackGrid Root = new(IsRow: true);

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

	[Doc("底部待辦摘要（只讀）；綁定 `VmMain.TodoText`。")]
	public TextBlock? _TxtTodo;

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
