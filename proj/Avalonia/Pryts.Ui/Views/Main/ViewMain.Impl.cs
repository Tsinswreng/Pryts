namespace Pryts.Ui.Views.Main;

using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Pryts.Client.Infra.Cfg;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.SessionList;
using Pryts.Ui.Views.Settings;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewMain 的函數實現，聲明見 ViewMain.cs。
public partial class ViewMain {
	[Doc("側邊欄是否收合；實例欄位讓同一視圖重畫時保持狀態。")]
	bool SidebarCollapsed;

	[Doc("側邊欄上次的寬度；折疊再展開時還原。")]
	f64 SidebarWidth = AppTheme.SidebarWidthPx;

	[Doc("全域快捷鍵是否已掛上；避免 Build 重入時重複註冊。")]
	bool ShortcutsWired;

	public partial ViewMain() {
		// Vm 由業務層的 Di 門面解析；容器尚未建立或未註冊時退回 Mk()。
		// 不能讓「預覽單一視圖」這種場合因為 Di 未初始化就崩掉。
		try {
			vm = Di.DiOrMk<VmMain>();
		} catch (Exception) {
			vm = VmMain.Mk(null, null);
		}

		// 全域主題只在第一個視圖建立時套用一次；沒有 Application（測試）時它是空操作。
		AppTheme.EnsureApplied();
	}

	protected override partial obj Build(VmMain Vm) {
		Vm.SessionsChanged = SyncSessions;
		// 資料夾選擇器由視圖注入：Vm 只認委託，測試給假實現即可。
		// 按鈕回調本就在 UI 線程，選擇器可直接開（與 PickImages 同款模式）。
		Vm.PickFolderAsync = PickFolderWithDialogAsync;
		// 效-7：切會話時統計歸零並立即刷一次（累加器屬於單一會話，殘留會算錯）。
		Vm.SessionActivated = SessId => {
			Vm.ResetStats();
			_ViewChat?.Vm.OpenSession(SessId);
			Vm.RefreshStats();
		};
		AppTheme.EnsureApplied();
		Root.Background = AppTheme.WindowBg;
		Root.ColumnDefinitions.Clear();
		_SidebarCol = new ColumnDefinition(new GridLength(SidebarCollapsed ? 0 : SidebarWidth));
		_SidebarCol.MinWidth = SidebarCollapsed ? 0 : AppTheme.SidebarMinWidth;
		_SidebarCol.MaxWidth = SidebarCollapsed ? 0 : AppTheme.SidebarMaxWidth;
		_SplitterCol = new ColumnDefinition(new GridLength(
			SidebarCollapsed ? 0 : AppTheme.SidebarSplitterWidth
		));
		Root.ColumnDefinitions.Add(_SidebarCol);
		Root.ColumnDefinitions.Add(_SplitterCol);
		Root.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		_SidebarSplitter = new GridSplitter {
			ResizeDirection = GridResizeDirection.Columns,
			ResizeBehavior = GridResizeBehavior.PreviousAndNext,
			Background = AppTheme.BorderColor,
			Width = AppTheme.SidebarSplitterWidth,
			HorizontalAlignment = HAlign.Stretch,
			VerticalAlignment = VAlign.Stretch,
			IsVisible = !SidebarCollapsed,
		};
		// 兩列: 自繪標題欄、內容。標題欄橫跨三欄, 內容才分側欄／分割條／主區。
		Root.RowDefinitions.Clear();
		Root.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
		Root.RowDefinitions.Add(new RowDefinition(GridLength.Star));

		Root.Children.Clear();
		// 具名局部變量直接用; _TitleBar 成員在首次 Build 時尚未賦值(舊代碼誤用成員導致啟動即崩)。
		var TitleBar = MkTitleBar(Vm);
		Root.Children(TitleBar, MkSidebar(Vm), _SidebarSplitter, MkMainColumn(Vm));
		// 標題欄佔第 0 行且橫跨三欄; 其餘三個子項落在第 1 行的三個欄位。
		Grid.SetRow(TitleBar, 0);
		Grid.SetColumnSpan(TitleBar, 3);
		Grid.SetRow(Root.Children[1], 1);
		Grid.SetRow(Root.Children[2], 1);
		Grid.SetRow(Root.Children[3], 1);
		Grid.SetColumn(Root.Children[1], 0);
		Grid.SetColumn(Root.Children[2], 1);
		Grid.SetColumn(Root.Children[3], 2);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		if (!ShortcutsWired) {
			ShortcutsWired = true;
			if (TopLevel.GetTopLevel(this) is { } Top) {
				Top.KeyDown += OnGlobalKeyDown;
			} else {
				Root.KeyDown += OnGlobalKeyDown;
			}
		}
		// 耗時初始化不能在建構器或 Build 裡做；由 Vm 的 Fire 啟動。
		Vm.Reload();
		Vm.RefreshStats();

		// 對話區新增事件時不會回呼主窗體；用低頻輪詢讓狀態列跟上。
		StatsTimer = new DispatcherTimer(
			TimeSpan.FromSeconds(5)
			,DispatcherPriority.Background
			,(_, _) => Vm.RefreshStats()
		);
		StatsTimer.Start();
	}

	public partial Control MkTopBar(VmMain Vm) {
		// 三欄：左側動作（Auto）｜空白（*）｜右側動作（Auto）。
		var Bar = new Grid {
			MinHeight = AppTheme.BarHeight,
			Height = AppTheme.BarHeight,
			Background = AppTheme.PanelBg,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		// 1: 左側：新建會話、模型下拉。按鈕之間不加 Margin，點擊判定無縫。
		var Left = new StackPanel {
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VAlign.Stretch,
		};
		var BtnNew = new Button()
			.With(B => {
				_BtnNewSession = B;
				B.Classes.Add(Cls.BarBtn);
				B.OnClick(_ => Vm.NewSession());
				B.Height = AppTheme.BarHeight;
				B.MinHeight = AppTheme.BarHeight;
			})
			.Content(Todo.I18n("新建會話"));
		var ModelLabel = new TextBlock {
			Text = Todo.I18n("模型"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(16, 0, 10, 0),
		};
		var CmbModel = new ComboBox {
			MinWidth = AppTheme.ModelComboMinWidth,
			Height = AppTheme.BarHeight,
			MinHeight = AppTheme.BarHeight,
			VerticalAlignment = VAlign.Stretch,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
		};
		_CmbModel = _CmbModel;
		_CmbModel.ItemsSource(Vm, x => x.Models);
		_CmbModel.SelectedItem(Vm, x => x.SelectedModelEntry, BindingMode.TwoWay);
		_CmbModel.ItemTemplate(new FuncDataTemplate<ModelEntry>((Entry, _) => {
			if (Entry is null) {
				return null;
			}
			return new TextBlock {
				Text = str.IsNullOrWhiteSpace(Entry.Name) ? Entry.Id : Entry.Name,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				VerticalAlignment = VAlign.Center,
			};
		}));
		Left.Children(BtnNew, ModelLabel, _CmbModel);

		// 2: 右側：權限切換、設定。兩顆按鈕相鄰，中間不留空隙。
		var Right = new StackPanel {
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VAlign.Stretch,
		};
		var BtnPerm = new Button()
			.With(B => {
				_BtnPerm = B;
				B.Classes.Add(Cls.BarBtn);
				B.OnClick(_ => Vm.TogglePerm());
				B.Height = AppTheme.BarHeight;
				B.MinHeight = AppTheme.BarHeight;
			});
		_BtnPerm.Content(Vm, x => x.PermText);
		var BtnSettings = new Button()
			.With(B => {
				_BtnSettings = B;
				B.Classes.Add(Cls.BarBtn);
				B.OnClick(_ => OpenSettings());
				B.Height = AppTheme.BarHeight;
				B.MinHeight = AppTheme.BarHeight;
			})
			.Content(Todo.I18n("設定"));
		Right.Children(_BtnPerm, _BtnSettings);

		Grid.SetColumn(Left, 0);
		Grid.SetColumn(Right, 2);
		Bar.Children(Left, Right);
		return Bar;
	}

	public partial Control MkContent(VmMain Vm) {
		// 1: 左側固定寬度，右側吃掉剩餘寬度。窄視窗時左側仍可讀。
		var Content = new Grid {
			Background = AppTheme.WindowBg,
			ClipToBounds = true,
		};
		Content.RowDefinitions.Add(new RowDefinition(GridLength.Star));
		Content.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(AppTheme.SidebarWidth, GridUnitType.Pixel)));
		Content.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		// 2: 兩個子視圖各自解析自己的 Vm；主視圖只負責接線與擺放。
		_ViewSessions = new ViewSessionList();
		_ViewChat = new ViewChat();
		_ViewSessions.Vm.OnOpen = Meta => Vm.ActivateSession(Meta);
		_ViewSessions.Vm.ReloadRequested = () => Vm.Reload();
		_ViewSessions.Vm.Store = Vm.Store;
		_ViewSessions.Vm.SessionDeleted = Vm.OnSessionDeleted;
		_ViewSessions.Vm.NewSessionRequested = Cwd => Vm.NewSessionAt(Cwd);
		_ViewSessions.Vm.NewWorkspaceRequested = Vm.NewWorkspace;
		_ViewSessions.Vm.RevealRequested = RevealFolder;
		_ViewSessions.Vm.ForkRequested = Meta => Vm.ForkSession(Meta);
		_ViewSessions.Vm.CanFork = () => Vm.Agent is not null;

		// 對話區（重新生成／fork）切到新會話時，同步左側清單的選中項。
		_ViewChat.Vm.SessionSwitched = Vm.OnSessionSwitched;
		// 效-7 接線：對話區每套用一條事件，轉發給主窗 Vm 的增量統計器。
		_ViewChat.Vm.EvApplied = Ev => Vm.FeedStat(Ev);

		Grid.SetColumn(_ViewSessions, 0);
		var ChatHost = new Border {
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1, 0, 0, 0),
			Child = _ViewChat,
		};
		Grid.SetColumn(ChatHost, 1);
		Content.Children(_ViewSessions, ChatHost);
		return Content;
	}

	public partial Control MkStatusBar(VmMain Vm) {
		var Bar = new Grid {
			MinHeight = AppTheme.BarHeight,
			Height = AppTheme.BarHeight,
			Background = AppTheme.PanelBg,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			Margin = new Thickness(16, 0, 12, 0),
		};
		_TxtStatus = Status;
		Status.Text(Vm, x => x.StatusText);

		// 用一條豎線把「狀態」與「權限」分開，右側不再像被截斷。
		var Divider = new Border {
			Width = 1,
			Background = AppTheme.BorderColor,
			Margin = AppTheme.StatusDividerMargin,
		};

		var Perm = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 16, 0),
		};
		Perm.Text(Vm, x => x.PermText);

		Grid.SetColumn(Status, 0);
		Grid.SetColumn(Divider, 1);
		Grid.SetColumn(Perm, 2);
		Bar.Children(Status, Divider, Perm);
		return Bar;
	}

	public partial void SyncSessions() {
		if (_ViewSessions is null) {
			return;
		}

		// 1: 整批替換。集合是共用參照，故主視圖與清單永遠看到同一份。
		var List = _ViewSessions.Vm;
		List.Sessions.Clear();
		foreach (var Meta in Vm.Sessions) {
			List.Sessions.Add(Meta);
		}
		List.StatusText = List.Sessions.Count == 0
			? Todo.I18n("尚無會話")
			: Todo.I18n($"共 {List.Sessions.Count} 個會話");

		// 2: 保持選中項。`SelectSilently` 不觸發 `OnOpen`，避免開啟兩次對話區。
		if (Vm.SelectedSession is not null) {
			List.SelectById(Vm.SelectedSession.Id);
		}
	}

	public partial void OpenSettings() {
		// 1: 設定做成獨立視窗而不是主視圖的一塊：它需要自己的鍵盤焦點與關閉語義。
		var Panel = new ViewSettings();
		Panel.Vm.OnSaved = () => Vm.RefreshCfg();

		var Window = new Window {
			Title = Todo.I18n("設定"),
			Width = 560,
			Height = 640,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Background = AppTheme.WindowBg,
			Content = Panel,
		};

		// 2: 有宿主視窗就開模態；沒有（單獨測試視圖）就普通顯示。
		var Owner = TopLevel.GetTopLevel(this) as Window;
		if (Owner is not null) {
			_ = Window.ShowDialog(Owner);
		} else {
			Window.Show();
		}
	}
}


public partial class ViewMain {
	[Doc("狀態列的低頻刷新計時器。")]
	DispatcherTimer? StatsTimer;


	public partial Control MkSidebar(VmMain Vm) {
		var Side = new Grid {
			Background = AppTheme.SidebarBg,
		};
		Side.RowDefinitions = new RowDefinitions("Auto,*,Auto");

		// 2: 新建會話：撐滿寬的次要底色按鈕。
		var BtnNew = new Button {
			Content = Todo.I18n("＋  新建會話"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = new CornerRadius(0),
			BorderThickness = new Thickness(0),
			Height = AppTheme.SidebarNewHeight,
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = AppTheme.SidebarNewPadding,
			Margin = AppTheme.SidebarNewMargin,
		};
		BtnNew.OnClick(_ => Vm.NewSession());

		// 3: 會話清單本體（工作區分組由 ViewSessionList 負責）。
		_ViewSessions = new ViewSessionList();
		_ViewSessions.Vm.OnOpen = Meta => Vm.ActivateSession(Meta);
		_ViewSessions.Vm.ReloadRequested = () => Vm.Reload();
		_ViewSessions.Vm.Store = Vm.Store;
		_ViewSessions.Vm.SessionDeleted = Vm.OnSessionDeleted;
		_ViewSessions.Vm.NewSessionRequested = Cwd => Vm.NewSessionAt(Cwd);
		_ViewSessions.Vm.NewWorkspaceRequested = Vm.NewWorkspace;
		_ViewSessions.Vm.RevealRequested = RevealFolder;
		_ViewSessions.Vm.ForkRequested = Meta => Vm.ForkSession(Meta);
		_ViewSessions.Vm.CanFork = () => Vm.Agent is not null;

		// 4: 底部「更多」。次要入口不再佔用頂部導航列，展開時向上長。
		// MoreMenu 的每一列都是按鈕；相鄰列不留點擊縫隙，高度與底色負責視覺區隔。
		var MoreMenu = new StackPanel { Spacing = 0, Margin = AppTheme.SidebarNavMargin };
		Control NavRow(str Glyph, str Text, Action Act) {
			var Btn = new Button {
				Content = new TextBlock {
					Text = $"{Glyph}  {Text}",
					FontSize = AppTheme.FontNormal,
					Foreground = AppTheme.TextSecondary,
					VerticalAlignment = VAlign.Center,
				},
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Height = AppTheme.SidebarNavRowHeight,
				HorizontalAlignment = HAlign.Stretch,
				HorizontalContentAlignment = HAlign.Left,
				Padding = AppTheme.SidebarNavRowPadding,
			};
			Btn.OnClick(_ => Act());
			return Btn;
		}
		MoreMenu.Children(NavRow("⚙", Todo.I18n("設定"), OpenSettings), NavRow("ⓘ", Todo.I18n("關於"), () => Vm.StatusText = Todo.I18n("Pryts · 本地 AI 轡")));
		MoreMenu.IsVisible(Vm, x => x.IsMoreOpen);

		var MoreLabel = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
		};
		MoreLabel.Text(Vm, x => x.MoreText);
		var MoreBtn = new Button {
			Content = MoreLabel,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Height = AppTheme.SidebarMoreHeight,
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = AppTheme.SidebarMorePadding,
		};
		MoreBtn.OnClick(_ => Vm.ToggleMore());
		// 底部「更多」要有不透明底色: 清單捲到底時最後一行會被裁一半,
		// 沒有底色就會像與「更多」重疊。
		var MoreArea = new StackPanel {
			VerticalAlignment = VAlign.Bottom,
			Background = AppTheme.SidebarBg,
		};
		MoreArea.Children(MoreMenu, MoreBtn);

		Grid.SetRow(BtnNew, 0);
		Grid.SetRow(_ViewSessions, 1);
		Grid.SetRow(MoreArea, 2);
		Side.Children(BtnNew, _ViewSessions, MoreArea);
		return Side;
	}

	[Doc("在檔案總管顯示指定目錄；失敗只寫狀態列。")]
	private void RevealFolder(str Cwd) {
		try {
			Process.Start(new ProcessStartInfo {
				FileName = "explorer.exe",
				Arguments = $"\"{Cwd}\"",
				UseShellExecute = true,
			});
		} catch (Exception Ex) {
			Vm.StatusText = Todo.I18n($"無法開啟資料夾：{Ex.Message}");
		}
	}

	[Doc("全域快捷鍵：Ctrl+Alt+N 新建、Ctrl+Shift+F 分叉；失敗時寫狀態列。")]
	private void OnGlobalKeyDown(object? Sender, KeyEventArgs E) {
		var Mods = E.KeyModifiers;
		if (E.Key == Key.N
			&& (Mods & KeyModifiers.Control) != 0
			&& (Mods & KeyModifiers.Alt) != 0) {
			E.Handled = true;
			var Sel = Vm.SelectedSession;
			if (Sel is null) {
				Vm.StatusText = Todo.I18n("快捷鍵失效：沒有選中會話");
				return;
			}
			Vm.NewSessionAt(Sel.Cwd);
			return;
		}
		if (E.Key == Key.F
			&& (Mods & KeyModifiers.Control) != 0
			&& (Mods & KeyModifiers.Shift) != 0) {
			E.Handled = true;
			var Sel = Vm.SelectedSession;
			if (Sel is null) {
				Vm.StatusText = Todo.I18n("快捷鍵失效：沒有選中會話");
				return;
			}
			if (Vm.Agent is null) {
				Vm.StatusText = Todo.I18n("快捷鍵失效：會話服務尚未註冊");
				return;
			}
			Vm.ForkSession(Sel);
		}
	}

	private partial void SetSidebarCollapsed(bool Collapsed) {
		if (Collapsed && _SidebarCol is not null && _SidebarCol.Width.Value > 0) {
			SidebarWidth = Math.Clamp(
				_SidebarCol.Width.Value
				,AppTheme.SidebarMinWidth
				,AppTheme.SidebarMaxWidth
			);
		}
		SidebarCollapsed = Collapsed;
		if (_SidebarCol is not null) {
			_SidebarCol.MinWidth = Collapsed ? 0 : AppTheme.SidebarMinWidth;
			_SidebarCol.MaxWidth = Collapsed ? 0 : AppTheme.SidebarMaxWidth;
			_SidebarCol.Width = new GridLength(Collapsed ? 0 : SidebarWidth);
		}
		if (_SplitterCol is not null) {
			_SplitterCol.Width = new GridLength(
				Collapsed ? 0 : AppTheme.SidebarSplitterWidth
			);
		}
		if (_SidebarSplitter is not null) {
			_SidebarSplitter.IsVisible = !Collapsed;
		}
		if (_BtnExpandSidebar is not null) {
			_BtnExpandSidebar.IsVisible = Collapsed;
		}
	}

	public partial Control MkMainColumn(VmMain Vm) {
		var Main = new Grid { Background = AppTheme.WindowBg };
		Main.RowDefinitions = new RowDefinitions("Auto,*,Auto");

		_ViewChat = new ViewChat();
		_ViewChat.Vm.SessionSwitched = Vm.OnSessionSwitched;

		var Header = MkHeader(Vm);
		var Tabs = MkTabs(Vm);
		var HeaderGrid = new Grid();
		HeaderGrid.RowDefinitions = new RowDefinitions("30,38");
		Grid.SetRow(Header, 0);
		Grid.SetRow(Tabs, 1);
		HeaderGrid.Children(Header, Tabs);
		var HeaderShell = new Border {
			MinHeight = AppTheme.HeaderMinHeight,
			Padding = AppTheme.HeaderPadding,
			Background = AppTheme.WindowBg,
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = AppTheme.HeaderBorderThickness,
			Child = HeaderGrid,
		};

		var Body = new Grid();
		Body.Children(_ViewChat);
		// 軌跡頁: 左邊列出本會話的事件行, 右邊看選中項的詳情。
		// 資料直接取對話區已投影好的 Items, 不另外再讀一次日誌。
		var TrailGrid = new Grid();
		TrailGrid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(340, GridUnitType.Pixel)));
		TrailGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		var TrailList = new ListBox {
			Background = AppTheme.PanelBg,
		};
		TrailList.ItemsSource(_ViewChat.Vm, x => x.Trail);
		TrailList.ItemTemplate(new FuncDataTemplate<VmTrailItem>((Item, _) => {
			if (Item is null) {
				return null;
			}
			var Row = new Grid();
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(48, GridUnitType.Pixel)));
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(96, GridUnitType.Pixel)));
			Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			var Time = new TextBlock {
				Text = Item.TimeText,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
			};
			var Kind = new TextBlock {
				Text = Item.KindText,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			var Snippet = new TextBlock {
				Text = Item.Summary,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextPrimary,
				TextTrimming = TextTrimming.CharacterEllipsis,
				VerticalAlignment = VAlign.Center,
			};
			Grid.SetColumn(Time, 0);
			Grid.SetColumn(Kind, 1);
			Grid.SetColumn(Snippet, 2);
			Row.Children(Time, Kind, Snippet);
			return new Border { Padding = new Thickness(8, 4), Child = Row };
		}));
		var Detail = new SelectableTextBlock {
			FontFamily = ChatStyles.MonoFont,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
			Padding = new Thickness(12),
		};
		TrailList.SelectionChanged += (_, _) => {
			Detail.Text = TrailList.SelectedItem is VmTrailItem One ? One.Detail : "";
		};

		Grid.SetColumn(TrailList, 0);
		Grid.SetColumn(Detail, 1);
		TrailGrid.Children(TrailList, Detail);
		TrailGrid.IsVisible(Vm, x => x.IsTrailTab);
		Body.Children(TrailGrid);
		_ViewChat.IsVisible(Vm, x => x.IsChatTab);

		var Status = MkBottomStatus(Vm);
		Grid.SetRow(HeaderShell, 0);
		Grid.SetRow(Body, 1);
		Grid.SetRow(Status, 2);
		Main.Children(HeaderShell, Body, Status);
		return Main;
	}

	public partial Control MkHeader(VmMain Vm) {
		var Bar = new Grid {
			Height = AppTheme.HeaderHeight,
			Background = Brushes.Transparent,
			Margin = AppTheme.HeaderMargin,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Left = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = AppTheme.HeaderLeftSpacing,
			VerticalAlignment = VAlign.Center,
		};
		_BtnExpandSidebar = new Button {
			Content = new TextBlock {
				Text = "▶",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextMuted,
			},
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = AppTheme.ExpandButtonPadding,
			VerticalAlignment = VAlign.Center,
			IsVisible = SidebarCollapsed,
		};
		_BtnExpandSidebar.OnClick(_ => SetSidebarCollapsed(false));
		ToolTip.SetTip(_BtnExpandSidebar, Todo.I18n("展開側欄"));
		var Title = new TextBlock {
			FontSize = AppTheme.FontLarge,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		Title.Text(Vm, x => x.TitleText);
		Left.Children(_BtnExpandSidebar, Title);

		var Caps = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 0,
			Height = AppTheme.HeaderCapsuleHeight,
			VerticalAlignment = VAlign.Center,
		};
		Border MkCap(Control Child) {
			return new Border {
				Background = AppTheme.CapsuleBg,
				CornerRadius = new CornerRadius(0),
				Padding = AppTheme.CapsulePadding,
				Height = AppTheme.HeaderCapsuleHeight,
				BorderBrush = AppTheme.BorderColor,
				BorderThickness = new Thickness(0, 0, 1, 0),
				Child = Child,
			};
		}
		TextBlock MkCapText() {
			return new TextBlock {
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
			};
		}
		var Perm = MkCapText();
		Perm.Text(Vm, x => x.ModeText);
		var Job = MkCapText();
		Job.Text(Vm, x => x.JobText);
		var JobCap = MkCap(Job);
		ToolTip.SetTip(JobCap, Todo.I18n("後台任務"));
		var Quota = MkCapText();
		Quota.Text(Vm, x => x.QuotaText);
		var QuotaCap = new Button {
			Content = Quota,
			Background = AppTheme.CapsuleBg,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = AppTheme.CapsulePadding,
			Height = AppTheme.HeaderCapsuleHeight,
			MinHeight = AppTheme.HeaderCapsuleHeight,
			Margin = new Thickness(0),
		};
		QuotaCap.OnClick(_ => OpenQuotaDialog());
		ToolTip.SetTip(QuotaCap, Todo.I18n("子智能體配額"));
		Caps.Children(MkCap(Perm), JobCap, QuotaCap);
		var CapsFrame = new Border {
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1),
			CornerRadius = new CornerRadius(0),
			Child = Caps,
			VerticalAlignment = VAlign.Center,
		};
		Grid.SetColumn(Left, 0);
		Grid.SetColumn(CapsFrame, 1);
		Bar.Children(Left, CapsFrame);
		return Bar;
	}

	public partial Control MkTabs(VmMain Vm) {
		// 列佈局用 StackGrid：兩個頁籤自動落號，右側留白欄手動指定（Star 佔位）。
		var Bar = new StackGrid(IsRow: false) {
			Height = AppTheme.TabHeight,
			Margin = AppTheme.TabsMargin,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		Control MkTab(ETab Tab, bool Chat) {
			var Label = new TextBlock {
				// 顯示文本經 Vm.TabText 翻譯；邏輯值是枚舉，文案改動不影響判斷。
				Text = Vm.TabText(Tab),
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextSecondary,
				VerticalAlignment = VAlign.Center,
				HorizontalAlignment = HAlign.Center,
			};
			void ApplyTabColor() {
				Label.Foreground = (Chat ? Vm.IsChatTab : Vm.IsTrailTab)
					? AppTheme.Accent
					: AppTheme.TextSecondary;
			}
			ApplyTabColor();
			Vm.PropertyChanged += (_, E) => {
				if (E.PropertyName is nameof(VmMain.ActiveTab)
					or nameof(VmMain.IsChatTab)
					or nameof(VmMain.IsTrailTab)) {
					ApplyTabColor();
				}
			};
			var Ind = new Border {
				Height = 2,
				Background = AppTheme.TabIndicator,
				HorizontalAlignment = HAlign.Stretch,
			};
			if (Chat) {
				Ind.IsVisible(Vm, x => x.IsChatTab);
			}
			else {
				Ind.IsVisible(Vm, x => x.IsTrailTab);
			}
			var Stack = new Grid { Height = AppTheme.TabHeight };
			Stack.RowDefinitions = new RowDefinitions("*,Auto");
			Grid.SetRow(Label, 0);
			Grid.SetRow(Ind, 1);
			Stack.Children(Label, Ind);

			var Btn = new Button {
				Content = Stack,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Padding = new Thickness(16, 0),
				Height = AppTheme.TabHeight,
			};
			Btn.OnClick(_ => Vm.SelectTab(Tab));
			Btn.PointerEntered += (_, _) => Label.Foreground = AppTheme.TextPrimary;
			Btn.PointerExited += (_, _) => ApplyTabColor();
			return Btn;
		}

		var ChatTab = MkTab(ETab.Chat, Chat: true);
		var TrailTab = MkTab(ETab.Trail, Chat: false);
		Bar.Children(ChatTab, TrailTab);
		return Bar;
	}

	public partial Control MkBottomStatus(VmMain Vm) {
		var Bar = new Grid {
			Height = AppTheme.StatusHeight,
			Background = AppTheme.PanelBg,
			Margin = AppTheme.StatusBarMargin,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Left = new TextBlock {
			Text = Vm.TurnStepsText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = AppTheme.StatusLeftMargin,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		Left.Text(Vm, x => x.TurnStepsText);
		ToolTip.SetTip(Left, Todo.I18n("本會話輪數、助手步數與輸出速度"));

		var Center = new TextBlock {
			Text = Vm.UsageText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			HorizontalAlignment = HAlign.Center,
			Margin = AppTheme.StatusCenterMargin,
		};
		Center.Text(Vm, x => x.UsageText);
		ToolTip.SetTip(Center, Todo.I18n("累計 token 與快取命中率"));

		var Context = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = AppTheme.StatusContextSpacing,
			VerticalAlignment = VAlign.Center,
			Margin = AppTheme.StatusRightMargin,
		};
		var Pct = new TextBlock {
			Text = Vm.ContextText,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Pct.Text(Vm, x => x.ContextText);
		var Progress = new ProgressBar {
			Minimum = 0,
			Maximum = 100,
			Width = AppTheme.ContextBarWidth,
			Height = AppTheme.ContextBarHeight,
			VerticalAlignment = VAlign.Center,
			Foreground = AppTheme.Accent,
			Background = AppTheme.BorderColor,
		};
		Progress.Value(Vm, x => x.ContextPercent);
		Context.Children(Pct, Progress);

		Grid.SetColumn(Left, 0);
		Grid.SetColumn(Center, 1);
		Grid.SetColumn(Context, 2);
		Bar.Children(Left, Center, Context);
		return Bar;
	}

	public partial void OpenQuotaDialog() {
		Vm.BeginQuotaEdit();
		var Panel = new StackPanel { Spacing = AppTheme.QuotaDialogSpacing, Margin = AppTheme.QuotaDialogPadding };
		Panel.Children(
			new TextBlock {
				Text = Todo.I18n("子智能體額度"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
			},
			new TextBlock {
				Text = Todo.I18n($"已建立 {Vm.QuotaUsed} · 上限 {Vm.QuotaLimit}"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			}
		);

		var Draft = new TextBlock {
			Text = Vm.QuotaLimitDraft.ToString(),
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
			HorizontalAlignment = HAlign.Center,
			MinWidth = 36,
		};
		var Minus = new Button { Content = "－", Width = 32, Height = 28, Padding = new Thickness(0) };
		Minus.OnClick(_ => {
			Vm.DecreaseQuotaDraft();
			Draft.Text = Vm.QuotaLimitDraft.ToString();
		});
		ToolTip.SetTip(Minus, Todo.I18n("減少"));
		var Plus = new Button { Content = "＋", Width = 32, Height = 28, Padding = new Thickness(0) };
		Plus.OnClick(_ => {
			Vm.IncreaseQuotaDraft();
			Draft.Text = Vm.QuotaLimitDraft.ToString();
		});
		ToolTip.SetTip(Plus, Todo.I18n("增加"));
		var Stepper = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
		Stepper.Children(
			new TextBlock {
				Text = Todo.I18n("本會話上限"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
				Width = 90,
			},
			Minus,
			Draft,
			Plus
		);
		Panel.Children(Stepper);

		Panel.Children(new TextBlock {
			Text = Todo.I18n("0 表示不限；只有你能改，模型沒有修改工具。"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
		});

		var Buttons = new Grid();
		Buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		var Cancel = new Button { Content = Todo.I18n("取消"), Height = 32 };
		var Ok = new Button { Content = Todo.I18n("確定"), Height = 32 };
		Ok.Classes.Add(AppTheme.Cls.Primary);
		Grid.SetColumn(Cancel, 0);
		Grid.SetColumn(Ok, 1);
		Buttons.Children(Cancel, Ok);
		Panel.Children(Buttons);

		var Window = new Window {
			Title = Todo.I18n("子智能體額度"),
			Width = 360,
			Height = 260,
			CanResize = false,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Background = AppTheme.WindowBg,
			Content = Panel,
		};
		Cancel.OnClick(_ => Window.Close());
		Ok.OnClick(_ => {
			Vm.ConfirmQuota();
			Window.Close();
		});
		var Owner = TopLevel.GetTopLevel(this) as Window;
		if (Owner is not null) {
			_ = Window.ShowDialog(Owner);
		} else {
			Window.Show();
		}
	}


	[Doc("取第一行並截短。")]
	private static str FirstLine(str Text) {
		if (str.IsNullOrEmpty(Text)) {
			return "";
		}
		var Line = Text.Split('\n')[0];
		return Line.Length <= 80 ? Line : Line[..80] + "…";
	}

	[Doc("最大化按鈕；切換狀態時要換圖標。")]
	Button? BtnMax;

	[Doc("""
	自繪標題欄。

	*為何要自繪*: 系統標題列在本專案的黑底上會留下淺色邊框與圓角,
	與整體視覺不一致; 視窗選項由桌面入口層設成 BorderOnly + 延伸到標題列,
	這條 Bar 就佔住那 36 DIP。

	*拖曳為何用 BeginMoveDrag*: 這是 Avalonia 提供的「交給系統拖視窗」路徑,
	自己算位移會在最大化與多螢幕下出錯。
	""")]
	public partial Control MkTitleBar(VmMain Vm) {
		var Bar = new Grid {
			Height = AppTheme.TitleBarHeight,
			Background = AppTheme.WindowBg,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Left = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 8,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 0, 0),
		};
		var SideToggle = new Button {
			Content = new TextBlock {
				Text = "◧",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextMuted,
			},
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = new Thickness(6, 2),
			VerticalAlignment = VAlign.Center,
		};
		SideToggle.OnClick(_ => SetSidebarCollapsed(!SidebarCollapsed));
		ToolTip.SetTip(SideToggle, Todo.I18n("收合或展開側欄"));
		Left.Children(
			SideToggle,
			new TextBlock {
				Text = "◈ Pryts",
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				VerticalAlignment = VAlign.Center,
			}
		);
		Grid.SetColumn(Left, 0);
		Bar.Children(Left);

		// 中間空白是拖曳區: 只在按到 Bar 本身（不是按鈕）時才拖。
		var Drag = new Border { Background = Brushes.Transparent };
		Grid.SetColumn(Drag, 1);
		Bar.Children(Drag);

		var Right = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 0,
			HorizontalAlignment = HAlign.Right,
		};
		var Max = MkWindowButton("□", ToggleMaximize, false, Todo.I18n("最大化／還原"));
		BtnMax = Max;
		Right.Children(
			MkWindowButton("—", () => {
				if (MkTopLevelWindow() is { } W) {
					W.WindowState = WindowState.Minimized;
				}
			}, false, Todo.I18n("最小化")),
			Max,
			MkWindowButton("✕", () => MkTopLevelWindow()?.Close(), true, Todo.I18n("關閉"))
		);
		Grid.SetColumn(Right, 2);
		Bar.Children(Right);

		Drag.PointerPressed += (_, E) => {
			if (E.GetCurrentPoint(Drag).Properties.IsLeftButtonPressed) {
				MkTopLevelWindow()?.BeginMoveDrag(E);
			}
		};
		Drag.DoubleTapped += (_, _) => ToggleMaximize();
		return Bar;
	}

	[Doc("方形視窗按鈕；關閉鈕 hover 紅底，其餘用次要底色。純圖標按鈕必須帶懸浮提示。")]
	public partial Button MkWindowButton(str Glyph, Action Do, bool IsClose, str Tip) {
		var Btn = new Button {
			Content = new TextBlock {
				Text = Glyph,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				HorizontalAlignment = HAlign.Center,
				VerticalAlignment = VAlign.Center,
			},
			Width = 46,
			Height = AppTheme.TitleBarHeight,
			Padding = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			BorderThickness = new Thickness(0),
			Background = Brushes.Transparent,
			HorizontalContentAlignment = HAlign.Center,
			VerticalContentAlignment = VAlign.Center,
		};
		Btn.PointerEntered += (_, _) => {
			Btn.Background = IsClose ? AppTheme.DangerBg : AppTheme.CapsuleBg;
		};
		Btn.PointerExited += (_, _) => {
			Btn.Background = Brushes.Transparent;
		};
		Btn.OnClick(_ => Do());
		ToolTip.SetTip(Btn, Tip);
		return Btn;
	}

	[Doc("最大化／還原；單視圖沒有視窗時是空操作。")]
	public partial void ToggleMaximize() {
		var W = MkTopLevelWindow();
		if (W is null) {
			return;
		}
		W.WindowState = W.WindowState == WindowState.Maximized
			? WindowState.Normal
			: WindowState.Maximized;
		UpdateMaximizeGlyph();
	}

	[Doc("取當前視窗；單視圖生命週期回 null。")]
	public partial Window? MkTopLevelWindow() {
		return TopLevel.GetTopLevel(this) as Window;
	}

	[Doc("依當前視窗狀態更新最大化按鈕的圖標。")]
	public partial void UpdateMaximizeGlyph() {
		if (BtnMax?.Content is TextBlock T) {
			T.Text = MkTopLevelWindow()?.WindowState == WindowState.Maximized ? "❐" : "□";
		}
	}

	public partial async Task<str?> PickFolderWithDialogAsync() {
		// 與 ViewChat.PickImagesAsync 同款模式：TopLevel 取不到（無視圖環境）就靜默回 null。
		var Top = TopLevel.GetTopLevel(this);
		if (Top is null) {
			return null;
		}
		var Folders = await Top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions {
			// 標題講清楚後果：選定的目錄會成為新工作區（會話的 Cwd）。
			Title = Todo.I18n("選擇工作區資料夾（新建會話將在此目錄工作）"),
			AllowMultiple = false,
		});
		// 單選；取消時回空清單。
		if (Folders.Count == 0) {
			return null;
		}
		// 非本地路徑（如遠端儲存）無法作為工作目錄，當作沒選。
		return Folders[0].TryGetLocalPath();
	}
}
