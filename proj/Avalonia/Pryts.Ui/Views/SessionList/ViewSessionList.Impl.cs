namespace Pryts.Ui.Views.SessionList;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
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
		Header.Children.Add(Title);
		Header.Children.Add(Status);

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
		BtnRow.Children.Add(BtnConfirm);
		BtnRow.Children.Add(BtnCancel);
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
		var Icons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppTheme.SidebarIconSpacing };
		Icons.Children.Add(MkIconBtn("⌕", Todo.I18n("搜尋會話"), () => Vm.StatusText = Todo.I18n("搜尋會話：尚未實作")));
		Icons.Children.Add(MkIconBtn("⇅", Todo.I18n("排序"), () => Vm.StatusText = Todo.I18n("排序：尚未實作")));
		Icons.Children.Add(MkIconBtn("＋", Todo.I18n("新建會話"), () => Vm.NewSessionRequested?.Invoke(Vm.Selected?.Cwd ?? "")));
		Grid.SetColumn(AreaTitle, 0);
		Grid.SetColumn(Icons, 1);
		AreaHead.Children.Add(AreaTitle);
		AreaHead.Children.Add(Icons);

		_GroupsHost = new StackPanel { Spacing = 2 };
		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _GroupsHost,
		};

		Vm.Sessions.CollectionChanged += (_, _) => RebuildGroups();
		Vm.PropertyChanged += (_, E) => {
			if (E.PropertyName == nameof(VmSessionList.Selected)) {
				RebuildGroups();
			}
		};
		RebuildGroups();

		var Root = new StackGrid(IsRow: true);
		Root.RowDefinitions = new RowDefinitions("Auto,Auto,*");
		Root.Children(ConfirmPanel, AreaHead, Scroll);
		return Root;
	}

	static Button MkIconBtn(str Glyph, str Tip, Action Act) {
		var Btn = new Button {
			Content = new TextBlock {
				Text = Glyph,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				HorizontalAlignment = HAlign.Center,
				VerticalAlignment = VAlign.Center,
			},
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Width = AppTheme.IconButtonSize,
			Height = AppTheme.IconButtonSize,
			Padding = AppTheme.IconButtonPadding,
			HorizontalContentAlignment = HAlign.Center,
		};
		Btn.PointerEntered += (_, _) => Btn.Background = AppTheme.IconHoverBg;
		Btn.PointerExited += (_, _) => Btn.Background = Brushes.Transparent;
		ToolTip.SetTip(Btn, Tip);
		Btn.OnClick(_ => Act());
		return Btn;
	}

	public partial void RebuildGroups() {
		if (_GroupsHost is null || _ListSessions is not null) {
			// 新版不再使用 ListBox；保留 _ListSessions 為 null 以表示已切換。
		}
		if (_GroupsHost is null) {
			return;
		}
		_GroupsHost.Children.Clear();
		var Vm = this.Vm;
		var Groups = Vm.Sessions
			.GroupBy(x => str.IsNullOrWhiteSpace(x.Cwd) ? "—" : x.Cwd)
			.Where(g => !_HiddenCwds.Contains(g.Key))
			.OrderByDescending(g => g.Max(x => x.UpdatedAt))
			.ToList();
		var SelectedCwd = Vm.Selected is { } Sel
			? (str.IsNullOrWhiteSpace(Sel.Cwd) ? "—" : Sel.Cwd)
			: "";
		var SelectionChanged = !str.Equals(_LastSelectedCwd, SelectedCwd, StringComparison.Ordinal);
		foreach (var G in Groups) {
			var Cwd = G.Key;
			var Name = Cwd.TrimEnd('/', '\\').Split('/', '\\').LastOrDefault() ?? Cwd;
			if (Name.Length > 18) {
				Name = Name[..18] + "…";
			}
			var All = G.OrderByDescending(x => x.UpdatedAt).ToList();
			if (SelectionChanged && Cwd == SelectedCwd) {
				_ExpandedCwds.Add(Cwd);
				_CollapsedCwds.Remove(Cwd);
			}
			var Collapsed = _CollapsedCwds.Contains(Cwd);
			var Expanded = _ExpandedCwds.Contains(Cwd);
			var Shown = Collapsed ? [] : (Expanded ? All : All.Take(8).ToList());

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
			HeadContent.Children.Add(new TextBlock {
				Text = Collapsed ? "▸" : "▾",
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
			});
			HeadContent.Children.Add(new TextBlock {
				Text = $"📁 {Name}",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				VerticalAlignment = VAlign.Center,
			});
			HeadContent.Children.Add(new TextBlock {
				Text = All.Count.ToString(),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
			});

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
				// 點整行是「收起／展開整個工作區」, 不是「顯示更多會話」。
				if (!_CollapsedCwds.Remove(Cwd)) {
					_CollapsedCwds.Add(Cwd);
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

			void ShowActions() {
				HeadRow.Background = AppTheme.GroupHoverBg;
				Plus.IsVisible = true;
				MenuBtn.IsVisible = true;
			}
			HeadRow.PointerEntered += (_, _) => ShowActions();
			Head.PointerEntered += (_, _) => ShowActions();
			HeadRow.PointerExited += (_, _) => {
				HeadRow.Background = Brushes.Transparent;
				Plus.IsVisible = false;
				MenuBtn.IsVisible = false;
			};
			HeadRow.Children.Add(Head);
			HeadRow.Children.Add(Plus);
			HeadRow.Children.Add(MenuBtn);
			_GroupsHost.Children.Add(HeadRow);

			foreach (var Meta in Shown) {
				var Selected = Vm.Selected?.Id == Meta.Id;
				var Title = str.IsNullOrWhiteSpace(Meta.Title) ? Meta.Id : Meta.Title;
				var Row = new Grid { Height = AppTheme.SidebarSessionRowHeight };
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
				Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
				var T = new TextBlock {
					Text = Title,
					FontSize = AppTheme.FontNormal,
					Foreground = AppTheme.TextPrimary,
					TextTrimming = TextTrimming.CharacterEllipsis,
					VerticalAlignment = VAlign.Center,
					Margin = AppTheme.SidebarSessionTitleMargin,
				};
				var Ago = new TextBlock {
					Text = Relative(Meta.UpdatedAt),
					FontSize = AppTheme.FontSmall,
					Foreground = AppTheme.TextMuted,
					VerticalAlignment = VAlign.Center,
				};
				Grid.SetColumn(T, 0);
				Grid.SetColumn(Ago, 1);
				Row.Children.Add(T);
				Row.Children.Add(Ago);
				if (Selected) {
					var Del = new Button {
						Content = new TextBlock { Text = Todo.I18n("刪除"), FontSize = AppTheme.FontSmall, Foreground = AppTheme.TextPrimary },
						Background = Brushes.Transparent,
						BorderThickness = new Thickness(0),
						CornerRadius = new CornerRadius(0),
						Padding = AppTheme.SidebarDeletePadding,
					};
					Del.OnClick(_ => Vm.RequestDelete(Meta));
					Grid.SetColumn(Del, 2);
					Row.Children.Add(Del);
				}
				var Btn = new Button {
					Content = Row,
					Background = Selected ? AppTheme.SelectedBg : Brushes.Transparent,
					BorderThickness = new Thickness(0),
					CornerRadius = new CornerRadius(0),
					HorizontalAlignment = HAlign.Stretch,
					HorizontalContentAlignment = HAlign.Stretch,
					Padding = new Thickness(0),
				};
				Btn.OnClick(_ => {
					Vm.Selected = Meta;
				});
				_GroupsHost.Children.Add(Btn);
			}
			if (!Collapsed && All.Count > 8) {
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
				_GroupsHost.Children.Add(More);
			}
		}
		_LastSelectedCwd = SelectedCwd;
	}

	static str Relative(i64 Ms) {
		if (Ms <= 0) {
			return "";
		}
		var Delta = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Ms;
		var Min = Delta / 60000;
		if (Min < 1) return Todo.I18n("剛剛");
		if (Min < 60) return Todo.I18n($"{Min} 分鐘");
		var H = Min / 60;
		if (H < 24) return Todo.I18n($"{H} 小時");
		var D = H / 24;
		return Todo.I18n($"{D} 天");
	}



}
