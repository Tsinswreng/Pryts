namespace Pryts.Ui.Views.SessionList;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Input.Platform;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewSessionList 的函數實現，聲明見 ViewSessionList.cs。
public partial class ViewSessionList {
	public partial ViewSessionList() {
		try {
			vm = Di.DiOrMk<VmSessionList>();
		} catch (Exception) {
			vm = VmSessionList.Mk();
		}
		// 剪貼簿是視圖層能力：Vm 不引用 Avalonia，經委託注入（測試可換假件）。
		Vm.ClipboardSetText = async Text => {
			var Top = TopLevel.GetTopLevel(this);
			if (Top?.Clipboard is null) {
				return;
			}
			await Top.Clipboard.SetTextAsync(Text);
		};
	}

	protected override partial obj Build(VmSessionList Vm) {
		// 1: 說明列。左邊是標題、右邊是數量；用 Grid 讓右邊靠右且不撐開。
		var Header = new Grid {
			Margin = AppTheme.SidebarHeaderMargin,
		};
		Header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var Title = new TextBlock {
			Text = Todo.I18n("會話"),
			FontSize = AppTheme.FontSubTitle,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
		};
		var Status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		}.Text(Vm, x => x.StatusText);
		Grid.SetColumn(Title, 0);
		Grid.SetColumn(Status, 1);
		Header.Children(Title, Status);

		// 2: 二次確認面板。不用阻塞對話框：面板就長在清單上方，點確認才真的刪。
		var ConfirmText = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
		}.Text(Vm, x => x.DeleteConfirmText);
		var BtnConfirm = new Button {
			Content = Todo.I18n("確認刪除"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 4),
		}.OnClick(_ => Vm.ConfirmDelete());
		BtnConfirm.Classes.Add(AppTheme.Cls.Danger);
		var BtnCancel = new Button {
			Content = Todo.I18n("取消"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			Padding = new Thickness(8, 4),
		}.OnClick(_ => Vm.CancelDelete());
		var BtnRow = new Grid();
		BtnRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		BtnRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Grid.SetColumn(BtnConfirm, 0);
		Grid.SetColumn(BtnCancel, 1);
		BtnRow.Children(BtnConfirm, BtnCancel);
		var ConfirmPanel = new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = new Thickness(10),
			Margin = new Thickness(8, 0, 8, 8),
			Child = new StackPanel { Spacing = 8 }.Children(ConfirmText, BtnRow),
		};
		ConfirmPanel.IsVisible(Vm, x => x.IsConfirmingDelete);

		// 3: 工作區分組清單。資料仍來自 Vm.Sessions；分組與展開狀態只活在視圖層。
		var AreaHead = new Grid { Margin = new Thickness(12, 6, 8, 4) };
		AreaHead.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		AreaHead.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var AreaTitle = new TextBlock {
			Text = Todo.I18n("工作區"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		_SearchBox = new TextBox {
			Watermark = Todo.I18n("搜尋標題或 Cwd"),
			FontSize = AppTheme.FontSmall,
			Height = AppTheme.ControlHeight,
			MinHeight = AppTheme.ControlHeight,
			Margin = AppTheme.SidebarSearchMargin,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = new CornerRadius(0),
			IsVisible = false,
		};
		_SearchBox.TextChanged += (_, _) => Vm.SearchText = _SearchBox.Text ?? "";

		var Icons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.SidebarIconSpacing };
		// 新建工作區排在最前（抄 dsh 側欄動作列的次序習慣：加號優先）。
		// 這是工作區唯一的「出生入口」：點它 → 資料夾選擇器 → 第一個會話建在選定目錄。
		var NewWsBtn = MkIconBtn("＋", Todo.I18n("新建工作區"), () => Vm.NewWorkspaceRequested?.Invoke());
		var SearchBtn = MkIconBtn("⌕", Todo.I18n("搜尋會話"), () => {
			_SearchBox.IsVisible = !_SearchBox.IsVisible;
			if (_SearchBox.IsVisible) {
				_SearchBox.Focus();
			}
		});
		var SortBtn = MkIconBtn("⇅", Todo.I18n("排序"), () => { });
		var SortFlyout = new MenuFlyout();
		var SortRecent = new MenuItem { Header = Todo.I18n("最近更新") };
		SortRecent.Click += (_, _) => {
			Vm.SortMode = ESessionSort.Recent;
			Vm.StatusText = Todo.I18n("排序：最近更新");
		};
		var SortName = new MenuItem { Header = Todo.I18n("名稱") };
		SortName.Click += (_, _) => {
			Vm.SortMode = ESessionSort.Name;
			Vm.StatusText = Todo.I18n("排序：名稱");
		};
		SortFlyout.Items.Add(SortRecent);
		SortFlyout.Items.Add(SortName);
		SortBtn.OnClick(_ => SortFlyout.ShowAt(SortBtn));
		Icons.Children(
			NewWsBtn,
			SearchBtn,
			SortBtn,
			MkIconBtn("＋", Todo.I18n("新建會話"), () => Vm.NewSessionRequested?.Invoke(Vm.Selected?.Cwd ?? ""))
		);
		Grid.SetColumn(AreaTitle, 0);
		Grid.SetColumn(Icons, 1);
		AreaHead.Children(AreaTitle, Icons);

		_RenameBox = new TextBox {
			Text = Vm.RenameText,
			FontSize = AppTheme.FontSmall,
			Height = AppTheme.ControlHeight,
			MinHeight = AppTheme.ControlHeight,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = new CornerRadius(0),
		}.Text(Vm, x => x.RenameText, BindingMode.TwoWay);
		_RenameBox.TextChanged += (_, _) => Vm.RenameText = _RenameBox.Text ?? "";
		var RenameSave = new Button {
			Content = Todo.I18n("保存"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			CornerRadius = new CornerRadius(0),
		}.OnClick(_ => Vm.ConfirmRename());
		RenameSave.Classes.Add(AppTheme.Cls.Primary);
		var RenameCancel = new Button {
			Content = Todo.I18n("取消"),
			FontSize = AppTheme.FontSmall,
			MinHeight = AppTheme.ControlHeight,
			CornerRadius = new CornerRadius(0),
		}.OnClick(_ => Vm.CancelRename());
		var RenameRow = new Grid();
		RenameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		RenameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		RenameRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Grid.SetColumn(_RenameBox, 0);
		Grid.SetColumn(RenameSave, 1);
		Grid.SetColumn(RenameCancel, 2);
		RenameRow.Children(_RenameBox, RenameSave);
		RenameRow.Children(RenameCancel);
		var RenamePanel = new Border {
			Background = AppTheme.PanelBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			Padding = AppTheme.SidebarRenamePadding,
			Margin = AppTheme.SidebarRenameMargin,
			Child = new StackPanel { Spacing = AppTheme.SidebarRenameSpacing }.Children(
				new TextBlock {
					Text = Todo.I18n("重命名會話"),
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
				},
				RenameRow
			),
		};
		RenamePanel.IsVisible(Vm, x => x.IsRenaming);

		// 會話列與組頭都是可點擊按鈕；相鄰列之間不留判定上的縫隙，視覺間隔由列高與底色提供。
		_GroupsHost = new StackPanel { Spacing = 0 };
		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _GroupsHost,
		};
		// 點側欄的展開／收起或「更多」時不要因焦點改變而自動滾動，否則按鈕會跑掉。
		ScrollViewer.SetBringIntoViewOnFocusChange(Scroll, false);

		Vm.Sessions.CollectionChanged += (_, _) => RequestRebuild();
		Vm.PropertyChanged += (_, E) => {
			if (E.PropertyName == nameof(VmSessionList.Selected)) {
				// 只換底色: 重建整棵樹是切會話卡一下的主因。
				ApplySelection();
				return;
			}
			if (E.PropertyName == nameof(VmSessionList.SearchText)
				|| E.PropertyName == nameof(VmSessionList.SortMode)
				|| E.PropertyName == nameof(VmSessionList.Renaming)) {
				RequestRebuild();
			}
		};
		Vm.FilterChanged = RequestRebuild;
		RebuildGroups();

		var Root = new StackGrid(IsRow: true);
		Root.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*");
		Root.Children(ConfirmPanel, AreaHead, _SearchBox, RenamePanel, Scroll);
		return Root;
	}

	static Button MkIconBtn(str Glyph, str Tip, Action Act) {
		var Label = new TextBlock {
			Text = Glyph,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};
		var Btn = new Button {
			Content = Label,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Width = AppTheme.IconButtonSize,
			Height = AppTheme.IconButtonSize,
			Padding = AppTheme.IconButtonPadding,
			HorizontalContentAlignment = HAlign.Center,
		};
		Btn.PointerEntered += (_, _) => {
			Btn.Background = AppTheme.IconHoverBg;
			Label.Foreground = AppTheme.Accent;
		};
		Btn.PointerExited += (_, _) => {
			Btn.Background = Brushes.Transparent;
			Label.Foreground = AppTheme.TextMuted;
		};
		ToolTip.SetTip(Btn, Tip);
		Btn.OnClick(_ => Act());
		return Btn;
	}

	[Doc("""
	請求重建左欄, 但把同一輪的多個請求合併成一次。

	*為何需要*: `SyncSessions` 會先清空再加回全部會話, 每次 Add 都觸發
	`CollectionChanged`; 直接重建的話, 二十條會話就是二十次整棵樹重建,
	切一次會話就卡一下。排到 Background 優先級後, 同一輪只重建一次。
	""")]
	public partial void RequestRebuild() {
		if (_RebuildQueued) {
			return;
		}
		_RebuildQueued = true;
		Avalonia.Threading.Dispatcher.UIThread.Post(() => {
			_RebuildQueued = false;
			RebuildGroups();
		}, Avalonia.Threading.DispatcherPriority.Background);
	}

	[Doc("只更新選中列的底色與強調色邊條, 不重建清單。")]
	public partial void ApplySelection() {
		foreach (var Pair in _RowBtns) {
			var IsSelected = Vm.Selected is { } Sel && Sel.Id == Pair.Key;
			Pair.Value.Background = IsSelected ? AppTheme.SelectedBg : Brushes.Transparent;
			Pair.Value.BorderBrush = IsSelected ? AppTheme.Accent : Brushes.Transparent;
		}
	}

	public partial void RebuildGroups() {
		if (_GroupsHost is null) {
			return;
		}
		_GroupsHost.Children.Clear();
		_RowBtns.Clear();
		var Vm = this.Vm;
		var Query = Vm.SearchText.Trim();

		bool Match(SessMeta Meta) {
			if (Vm.IsArchived(Meta)) {
				return false;
			}
			if (Query.Length == 0) {
				return true;
			}
			var Title = str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
			return Title.Contains(Query, StringComparison.OrdinalIgnoreCase)
				|| Meta.Cwd.Contains(Query, StringComparison.OrdinalIgnoreCase);
		}

		static str DirName(str Cwd) {
			return Cwd.TrimEnd('/', '\\').Split('/', '\\').LastOrDefault() ?? Cwd;
		}

		var Groups = Vm.Sessions
			.Where(Match)
			.GroupBy(x => str.IsNullOrWhiteSpace(x.Cwd) ? "—" : x.Cwd)
			.Where(g => !_HiddenCwds.Contains(g.Key))
			.Select(g => {
				var All = g.ToList();
				All.Sort((A, B) => {
					var APin = Vm.IsPinned(A);
					var BPin = Vm.IsPinned(B);
					if (APin != BPin) {
						return BPin.CompareTo(APin);
					}
					if (Vm.SortMode == ESessionSort.Name) {
						var AT = str.IsNullOrWhiteSpace(A.Title) ? A.Id : A.Title;
						var BT = str.IsNullOrWhiteSpace(B.Title) ? B.Id : B.Title;
						var ByName = str.Compare(AT, BT, StringComparison.OrdinalIgnoreCase);
						if (ByName != 0) {
							return ByName;
						}
					}
					return B.UpdatedAt.CompareTo(A.UpdatedAt);
				});
				return (Cwd: g.Key, All);
			})
			.ToList();

		if (Vm.SortMode == ESessionSort.Name) {
			Groups.Sort((A, B) => str.Compare(
				DirName(A.Cwd), DirName(B.Cwd), StringComparison.OrdinalIgnoreCase
			));
		} else {
			Groups.Sort((A, B) => {
				var AMax = A.All.Count == 0 ? 0 : A.All.Max(x => x.UpdatedAt);
				var BMax = B.All.Count == 0 ? 0 : B.All.Max(x => x.UpdatedAt);
				return BMax.CompareTo(AMax);
			});
		}

		var SelectedCwd = Vm.Selected is { } Sel
			? (str.IsNullOrWhiteSpace(Sel.Cwd) ? "—" : Sel.Cwd)
			: "";
		var SelectionChanged = !str.Equals(_LastSelectedCwd, SelectedCwd, StringComparison.Ordinal);

		foreach (var G in Groups) {
			var Cwd = G.Cwd;
			var All = G.All;
			var Name = DirName(Cwd);
			if (Name.Length > 18) {
				Name = Name[..18] + "…";
			}
			if (SelectionChanged && Cwd == SelectedCwd) {
				_ExpandedCwds.Add(Cwd);
			}
			var Expanded = _ExpandedCwds.Contains(Cwd);
			var Shown = Expanded ? All : All.Take(8).ToList();

			var HeadRow = new Grid {
				Height = AppTheme.SidebarGroupHeadHeight,
				Background = Brushes.Transparent,
			};
			HeadRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			HeadRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
			HeadRow.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

			var HeadContent = new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = AppTheme.SidebarGroupSpacing,
				VerticalAlignment = VAlign.Center,
			};
			HeadContent.Children(
				new TextBlock {
					Text = Expanded ? "▾" : "▸",
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
					VerticalAlignment = VAlign.Center,
				},
				new TextBlock {
					Text = $"📁 {Name}",
					FontSize = AppTheme.FontNormal,
					Foreground = AppTheme.TextPrimary,
					VerticalAlignment = VAlign.Center,
				},
				new TextBlock {
					Text = All.Count.ToString(),
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
					VerticalAlignment = VAlign.Center,
				}
			);

			var Head = new Button {
				Content = HeadContent,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				HorizontalAlignment = HAlign.Stretch,
				HorizontalContentAlignment = HAlign.Left,
				Padding = AppTheme.SidebarGroupHeadMargin,
				Margin = new Thickness(0),
			};
			Grid.SetColumnSpan(Head, 3);
			Head.OnClick(_ => {
				if (!_ExpandedCwds.Remove(Cwd)) {
					_ExpandedCwds.Add(Cwd);
				}
				RebuildGroups();
			});

			var Plus = MkIconBtn("＋", Todo.I18n("在此工作區新建會話"), () => {
				Vm.NewSessionRequested?.Invoke(Cwd is "—" ? "" : Cwd);
			});
			var MenuBtn = MkIconBtn("⋯", Todo.I18n("工作區選單"), () => { });
			Plus.IsVisible = false;
			MenuBtn.IsVisible = false;
			Plus.Margin = AppTheme.SidebarGroupActionMargin;
			MenuBtn.Margin = AppTheme.SidebarGroupActionMargin;
			Grid.SetColumn(Plus, 1);
			Grid.SetColumn(MenuBtn, 2);

			var Flyout = new MenuFlyout();
			var ItemNew = new MenuItem { Header = Todo.I18n("新建會話") };
			ItemNew.Click += (_, _) => Vm.NewSessionRequested?.Invoke(Cwd is "—" ? "" : Cwd);
			var ItemReveal = new MenuItem { Header = Todo.I18n("在資料夾顯示") };
			ItemReveal.Click += (_, _) => Vm.RevealRequested?.Invoke(Cwd is "—" ? "" : Cwd);
			var ItemDelete = new MenuItem {
				Header = Todo.I18n("刪除工作區"),
				IsEnabled = All.Count == 0,
			};
			ItemDelete.Click += (_, _) => {
				if (All.Count == 0) {
					_HiddenCwds.Add(Cwd);
					RebuildGroups();
				}
			};
			Flyout.Items.Add(ItemNew);
			Flyout.Items.Add(ItemReveal);
			Flyout.Items.Add(ItemDelete);
			MenuBtn.OnClick(_ => Flyout.ShowAt(MenuBtn));

			void ShowGroupActions() {
				HeadRow.Background = AppTheme.GroupHoverBg;
				Plus.IsVisible = true;
				MenuBtn.IsVisible = true;
			}
			HeadRow.PointerEntered += (_, _) => ShowGroupActions();
			Head.PointerEntered += (_, _) => ShowGroupActions();
			HeadRow.PointerExited += (_, _) => {
				HeadRow.Background = Brushes.Transparent;
				Plus.IsVisible = false;
				MenuBtn.IsVisible = false;
			};
			HeadRow.Children(Head, Plus);
			HeadRow.Children(MenuBtn);
			_GroupsHost.Children(HeadRow);

			// 展開後把「收起」按鈕留在前 8 列之後、其餘會話之前；滑鼠不用移，原位再點即可收起。
			Button? FirstExtraBtn = null;
			var RowNo = 0;
			foreach (var Meta in Shown) {
				var Selected = Vm.Selected?.Id == Meta.Id;
				var Title = str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
				var Row = new Grid { Height = AppTheme.SidebarSessionRowHeight };
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
				var T = new TextBlock {
					Text = Title,
					FontSize = AppTheme.FontNormal,
					Foreground = AppTheme.TextPrimary,
					TextTrimming = TextTrimming.CharacterEllipsis,
					TextWrapping = TextWrapping.NoWrap,
					VerticalAlignment = VAlign.Center,
					Margin = AppTheme.SidebarSessionTitleMargin,
					// 星號欄要能縮到 0, 標題才會被省略而不是壓在時間上。
					MinWidth = 0,
					ClipToBounds = true,
				};
				var Ago = new TextBlock {
					Text = Relative(Meta.UpdatedAt),
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
					VerticalAlignment = VAlign.Center,
					MinWidth = 44,
					TextAlignment = TextAlignment.Right,
					Margin = new Thickness(6, 0, 4, 0),
				};
				var PinMark = new TextBlock {
					Text = "📌",
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
					VerticalAlignment = VAlign.Center,
					IsVisible = Vm.IsPinned(Meta),
					Margin = AppTheme.SidebarPinMargin,
				};
				var Actions = new StackPanel {
					Orientation = Orientation.Horizontal,
					// 兩個圖標按鈕直接相接，不留點擊空洞。
					Spacing = 0,
					IsVisible = false,
				};
				var More = MkIconBtn("⋯", Todo.I18n("會話選單"), () => { });
				var Del = MkIconBtn("✕", Todo.I18n("刪除會話"), () => Vm.RequestDelete(Meta));
				Actions.Children(More, Del);

				Grid.SetColumn(T, 0);
				Grid.SetColumn(Ago, 1);
				Grid.SetColumn(PinMark, 2);
				Grid.SetColumn(Actions, 3);
				Row.Children(T, Ago);
				Row.Children(PinMark, Actions);

				var Btn = new Button {
					Content = Row,
					Background = Selected ? AppTheme.SelectedBg : Brushes.Transparent,
					BorderBrush = Selected ? AppTheme.Accent : Brushes.Transparent,
					BorderThickness = new Thickness(3, 0, 0, 0),
					CornerRadius = new CornerRadius(0),
					HorizontalAlignment = HAlign.Stretch,
					HorizontalContentAlignment = HAlign.Stretch,
					Padding = new Thickness(0),
				};
				Btn.OnClick(_ => Vm.Selected = Meta);
				Btn.PointerEntered += (_, _) => {
					if (!Selected) {
						Btn.Background = AppTheme.HoverBg;
					}
					Actions.IsVisible = true;
				};
				Btn.PointerExited += (_, _) => {
					if (!Selected) {
						Btn.Background = Brushes.Transparent;
					}
					Actions.IsVisible = false;
				};
				Btn.ContextMenu = MkSessionContextMenu(Meta);
				var MoreFlyout = new MenuFlyout();
				foreach (var Item in MkSessionMenuItems(Meta)) {
					MoreFlyout.Items.Add(Item);
				}
				More.OnClick(_ => MoreFlyout.ShowAt(More));
				_GroupsHost.Children(Btn);
				if (RowNo == 8) {
					FirstExtraBtn = Btn;
				}
				RowNo++;
			}
			if (All.Count > 8) {
				var More = new Button {
					Content = new TextBlock {
						Text = Expanded
							? Todo.I18n("收起")
							: Todo.I18n($"展開其餘 {All.Count - 8} 個會話"),
						FontSize = AppTheme.FontSmall,
						Foreground = AppTheme.TextMuted,
					},
					Background = Brushes.Transparent,
					BorderThickness = new Thickness(0),
					CornerRadius = new CornerRadius(0),
					HorizontalAlignment = HAlign.Stretch,
					HorizontalContentAlignment = HAlign.Left,
					Padding = AppTheme.SidebarGroupMoreMargin,
				};
				More.OnClick(_ => {
					if (!_ExpandedCwds.Remove(Cwd)) {
						_ExpandedCwds.Add(Cwd);
					}
					RebuildGroups();
				});
				_GroupsHost.Children(More);
				// 展開狀態下，More 按鈕預設被加在全部會話之後；移到第 9 列之前，
				// 讓展開／收起的按鈕位置固定，滑鼠不用追著它跑。
				if (FirstExtraBtn is not null) {
					_GroupsHost.Children.Remove(More);
					_GroupsHost.Children.Insert(_GroupsHost.Children.IndexOf(FirstExtraBtn), More);
				}
			}
		}

		if (Groups.Count == 0) {
			_GroupsHost.Children(new TextBlock {
				Text = Query.Length == 0 ? Todo.I18n("尚無會話") : Todo.I18n("沒有符合的會話"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				Margin = AppTheme.SidebarEmptyMargin,
			});
		}
		_LastSelectedCwd = SelectedCwd;
	}

	ContextMenu MkSessionContextMenu(SessMeta Meta) {
		var Ctx = new ContextMenu();
		foreach (var Item in MkSessionMenuItems(Meta)) {
			Ctx.Items.Add(Item);
		}
		return Ctx;
	}

	IList<MenuItem> MkSessionMenuItems(SessMeta Meta) {
		var Vm = this.Vm;
		var Pin = new MenuItem {
			Header = Vm.IsPinned(Meta) ? Todo.I18n("📌 取消置頂") : Todo.I18n("📌 置頂會話"),
		};
		Pin.Click += (_, _) => Vm.TogglePin(Meta);

		var Rename = new MenuItem { Header = Todo.I18n("✎ 重命名") };
		Rename.IsEnabled = Vm.Store is not null;
		if (!Rename.IsEnabled) {
			ToolTip.SetTip(Rename, Todo.I18n("會話存儲尚未註冊"));
		}
		Rename.Click += (_, _) => Vm.BeginRename(Meta);

		var Fork = new MenuItem { Header = Todo.I18n("⑂ 分叉會話") };
		Fork.IsEnabled = Vm.ForkRequested is not null
			&& (Vm.CanFork?.Invoke() ?? true);
		if (!Fork.IsEnabled) {
			ToolTip.SetTip(Fork, Todo.I18n("會話服務尚未就緒，無法分叉"));
		}
		Fork.Click += (_, _) => Vm.ForkRequested?.Invoke(Meta);

		var Copy = new MenuItem { Header = Todo.I18n("⧉ 複製 Session ID") };
		Copy.Click += (_, _) => Vm.CopyId(Meta);

		var Archive = new MenuItem { Header = Todo.I18n("▣ 歸檔會話") };
		Archive.Click += (_, _) => Vm.Archive(Meta);

		var Delete = new MenuItem { Header = Todo.I18n("🗑 刪除會話") };
		Delete.IsEnabled = Vm.Store is not null;
		if (!Delete.IsEnabled) {
			ToolTip.SetTip(Delete, Todo.I18n("會話存儲尚未註冊"));
		}
		Delete.Click += (_, _) => Vm.RequestDelete(Meta);
		return [Pin, Rename, Fork, Copy, Archive, Delete];
	}

	static str Relative(i64 Ms) {
		if (Ms <= 0) {
			return "";
		}
		var Delta = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Ms;
		var Min = Delta / 60000;
		if (Min < 1) {
			return Todo.I18n("剛剛");
		}
		if (Min < 60) {
			return Todo.I18n($"{Min} 分鐘");
		}
		var H = Min / 60;
		if (H < 24) {
			return Todo.I18n($"{H} 小時");
		}
		var D = H / 24;
		return Todo.I18n($"{D} 天");
	}



}
