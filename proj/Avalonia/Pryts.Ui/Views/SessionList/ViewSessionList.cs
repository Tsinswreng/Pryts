namespace Pryts.Ui.Views.SessionList;

using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Controls.Primitives;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
左側會話清單視圖。

*版面*：上方說明文字、下方可滾動的清單，最後一列吃掉剩餘高度。
清單外再包一層 `ScrollViewer`：`ListBox` 自己的滾動區只負責虛擬化，
外層才是「內容再長也看得到」的保證。

*選中行為*：`ListBox.SelectedItem` 雙向綁到 `VmSessionList.Selected`；
由 ViewModel 的 setter 回呼主窗體，視圖不自行決定要開哪個對話區。
""")]
public partial class ViewSessionList : AppViewBase<VmSessionList> {
	[Doc("唯一的無參構造器。")]
	public partial ViewSessionList();

	[Doc("根容器：說明列／清單列。")]
	public StackGrid Root = new(IsRow: true);

	[Doc("清單上方的說明文字。綁定 `VmSessionList.StatusText`。")]
	public TextBlock? _TxtStatus;

	[Doc("會話清單。")]
	public ListBox? _ListSessions;

	[Doc("每列的刪除按鈕；選中／hover 時才顯示，故需要按 id 找回。")]
	readonly Dictionary<str, Button> _DeleteButtons = new(StringComparer.Ordinal);

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmSessionList Vm);

	[Doc("工作區分組容器；選中項或清單變動時整批重建。")]
	StackPanel? _GroupsHost;

	[Doc("已展開的工作區目錄。")]
	[Doc("重建請求是否已排隊；多次請求合併成一次, 避免整批替換會話時每加一條就重建整棵樹。")]
	bool _RebuildQueued;

	[Doc("會話 id → 該列的按鈕；切換選中時只改底色, 不重建。")]
	readonly Dictionary<str, Button> _RowBtns = new(StringComparer.Ordinal);

	readonly HashSet<str> _ExpandedCwds = new(StringComparer.Ordinal);

	[Doc("""
	被收合的工作區目錄。

	*為何與 `_ExpandedCwds` 分開*: 那個是「展開其餘 N 個會話」的狀態,
	控制組內要不要全部列出; 這個是「整個工作區收起來」, 控制要不要顯示組內會話。
	兩件事混在一起時, 箭頭指向收合但清單仍然照列, 使用者會以為按了沒反應。
	""")]
	readonly HashSet<str> _CollapsedCwds = new(StringComparer.Ordinal);

	[Doc("上一次選中的工作區；用來只在選中變更時自動展開，不阻止使用者手動收起。")]
	str _LastSelectedCwd = "";

	[Doc("使用者明確刪除的空工作區；不顯示在工作區清單。")]
	readonly HashSet<str> _HiddenCwds = new(StringComparer.Ordinal);

	[Doc("搜尋輸入框；搜尋圖標切換顯示與焦點。")]
	TextBox? _SearchBox;

	[Doc("重命名輸入框。")]
	TextBox? _RenameBox;

	[Doc("重建工作區分組。")]
	public partial void RebuildGroups();

	[Doc("請求重建左欄；同一輪的多個請求會合併成一次。")]
	public partial void RequestRebuild();

	[Doc("只更新選中列的底色，不重建清單。")]
	public partial void ApplySelection();

}
