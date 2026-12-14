namespace Pryts.Ui.Views.Main;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Pryts.Ui.Infra;
using Pryts.Ui.Views.Chat;
using Pryts.Ui.Views.SessionList;
using Pryts.Ui.Views.Settings;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewMain 的函數實現，聲明見 ViewMain.cs。
public partial class ViewMain {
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
		Vm.SessionActivated = SessId => _ViewChat?.Vm.OpenSession(SessId);
		AppTheme.EnsureApplied();

		Root.Background = AppTheme.WindowBg;
		Root.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(AppTheme.RailWidth)));
		_SidebarCol = new ColumnDefinition(new GridLength(AppTheme.SidebarWidthPx));
		Root.ColumnDefinitions.Add(_SidebarCol);
		Root.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		Root.Children.Add(MkRail(Vm));
		Root.Children.Add(MkSidebar(Vm));
		Root.Children.Add(MkMainColumn(Vm));
		Grid.SetColumn(Root.Children[0], 0);
		Grid.SetColumn(Root.Children[1], 1);
		Grid.SetColumn(Root.Children[2], 2);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		// 耗時初始化不能在建構器或 Build 裡做；由 Vm 的 Fire 啟動。
		Vm.Reload();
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
		_CmbModel = CmbModel;
		CmbModel.ItemsSource(Vm, x => x.Models);
		CmbModel.SelectedItem(Vm, x => x.SelectedModel, BindingMode.TwoWay);
		Left.Children.Add(BtnNew);
		Left.Children.Add(ModelLabel);
		Left.Children.Add(CmbModel);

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
		BtnPerm.Content(Vm, x => x.PermText);
		var BtnSettings = new Button()
			.With(B => {
				_BtnSettings = B;
				B.Classes.Add(Cls.BarBtn);
				B.OnClick(_ => OpenSettings());
				B.Height = AppTheme.BarHeight;
				B.MinHeight = AppTheme.BarHeight;
			})
			.Content(Todo.I18n("設定"));
		Right.Children.Add(BtnPerm);
		Right.Children.Add(BtnSettings);

		Grid.SetColumn(Left, 0);
		Grid.SetColumn(Right, 2);
		Bar.Children.Add(Left);
		Bar.Children.Add(Right);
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

		// 對話區（重新生成／fork）切到新會話時，同步左側清單的選中項。
		_ViewChat.Vm.SessionSwitched = Vm.OnSessionSwitched;

		Grid.SetColumn(_ViewSessions, 0);
		var ChatHost = new Border {
			BorderBrush = AppTheme.BorderColor,
			BorderThickness = new Thickness(1, 0, 0, 0),
			Child = _ViewChat,
		};
		Grid.SetColumn(ChatHost, 1);
		Content.Children.Add(_ViewSessions);
		Content.Children.Add(ChatHost);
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
		Bar.Children.Add(Status);
		Bar.Children.Add(Divider);
		Bar.Children.Add(Perm);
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
	public partial Control MkRail(VmMain Vm) {
		var Rail = new Grid {
			Background = AppTheme.RailBg,
		};
		Rail.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*,Auto");

		Control IconBtn(str Glyph, str Tip, Action Act, bool Active = false) {
			var Btn = new Button {
				Content = new TextBlock {
					Text = Glyph,
					FontSize = AppTheme.FontLarge,
					Foreground = Active ? AppTheme.TextPrimary : AppTheme.TextMuted,
					HorizontalAlignment = HAlign.Center,
					VerticalAlignment = VAlign.Center,
				},
				Background = Active ? AppTheme.CapsuleBg : Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Height = 44,
				HorizontalAlignment = HAlign.Stretch,
				HorizontalContentAlignment = HAlign.Center,
				Padding = new Thickness(0),
			};
			ToolTip.SetTip(Btn, Tip);
			Btn.OnClick(_ => Act());
			return Btn;
		}

		var Chat = IconBtn("☰", Todo.I18n("對話"), () => Vm.SelectTab("對話"), Active: true);
		var Tasks = IconBtn("▤", Todo.I18n("任務"), () => Vm.StatusText = Todo.I18n("任務：尚未實作"));
		var Plugins = IconBtn("◇", Todo.I18n("插件"), () => Vm.StatusText = Todo.I18n("插件：尚未實作"));
		var Settings = IconBtn("⚙", Todo.I18n("設定"), OpenSettings);

		var Add = IconBtn("＋", Todo.I18n("新建會話"), () => Vm.NewSession());
		Grid.SetRow(Chat, 0);
		Grid.SetRow(Tasks, 1);
		Grid.SetRow(Plugins, 2);
		Grid.SetRow(Settings, 3);
		Grid.SetRow(Add, 5);
		Rail.Children.Add(Chat);
		Rail.Children.Add(Tasks);
		Rail.Children.Add(Plugins);
		Rail.Children.Add(Settings);
		Rail.Children.Add(Add);
		return Rail;
	}

	public partial Control MkSidebar(VmMain Vm) {
		var Side = new Grid {
			Background = AppTheme.SidebarBg,
		};
		Side.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*");

		// 1: logo 列，右側折疊鈕把側欄收到 0 寬。
		var Logo = new Grid { Margin = new Thickness(16, 12, 8, 8) };
		Logo.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Logo.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		var Brand = new TextBlock {
			Text = "◆ Pryts",
			FontSize = AppTheme.FontLarge,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
		};
		var Collapse = new Button {
			Content = new TextBlock { Text = "◧", FontSize = AppTheme.FontNormal, Foreground = AppTheme.TextMuted },
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = new CornerRadius(0),
			Padding = new Thickness(6, 2),
		};
		Collapse.OnClick(_ => {
			if (_SidebarCol is not null) {
				_SidebarCol.Width = _SidebarCol.Width.Value > 0
					? new GridLength(0)
					: new GridLength(AppTheme.SidebarWidthPx);
			}
		});
		Grid.SetColumn(Brand, 0);
		Grid.SetColumn(Collapse, 1);
		Logo.Children.Add(Brand);
		Logo.Children.Add(Collapse);

		// 2: 新建會話：撐滿寬的次要底色按鈕。
		var BtnNew = new Button {
			Content = Todo.I18n("＋  新建會話"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = new CornerRadius(0),
			BorderThickness = new Thickness(0),
			Height = 34,
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Padding = new Thickness(12, 0),
			Margin = new Thickness(12, 4, 12, 10),
		};
		BtnNew.OnClick(_ => Vm.NewSession());

		// 3: 導航列，圖標＋文字。
		var Nav = new StackPanel { Spacing = 2, Margin = new Thickness(8, 0, 8, 10) };
		Control NavRow(str Glyph, str Text, Action Act) {
			var Btn = new Button {
				Content = new TextBlock {
					Text = $"{Glyph}  {Text}",
					FontSize = AppTheme.FontNormal,
					Foreground = AppTheme.TextMuted,
					VerticalAlignment = VAlign.Center,
				},
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Height = 30,
				HorizontalAlignment = HAlign.Stretch,
				HorizontalContentAlignment = HAlign.Left,
				Padding = new Thickness(8, 0),
			};
			Btn.OnClick(_ => Act());
			return Btn;
		}
		Nav.Children.Add(NavRow("⚙", Todo.I18n("設定"), OpenSettings));
		Nav.Children.Add(NavRow("◆", Todo.I18n("技能"), () => Vm.StatusText = Todo.I18n("技能：尚未實作")));
		Nav.Children.Add(NavRow("ⓘ", Todo.I18n("關於"), () => Vm.StatusText = Todo.I18n("Pryts · 本地 AI 轡")));

		// 4: 會話清單本體（沿用既有清單視圖）。
		_ViewSessions = new ViewSessionList();
		_ViewSessions.Vm.OnOpen = Meta => Vm.ActivateSession(Meta);
		_ViewSessions.Vm.ReloadRequested = () => Vm.Reload();
		_ViewSessions.Vm.Store = Vm.Store;
		_ViewSessions.Vm.SessionDeleted = Vm.OnSessionDeleted;

		Grid.SetRow(Logo, 0);
		Grid.SetRow(BtnNew, 1);
		Grid.SetRow(Nav, 2);
		Grid.SetRow(_ViewSessions, 3);
		Side.Children.Add(Logo);
		Side.Children.Add(BtnNew);
		Side.Children.Add(Nav);
		Side.Children.Add(_ViewSessions);
		return Side;
	}

	public partial Control MkMainColumn(VmMain Vm) {
		var Main = new Grid { Background = AppTheme.WindowBg };
		Main.RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto");

		_ViewChat = new ViewChat();
		_ViewChat.Vm.SessionSwitched = Vm.OnSessionSwitched;

		var Header = MkHeader(Vm);
		var Tabs = MkTabs(Vm);

		var Body = new Grid();
		Body.Children.Add(_ViewChat);
		var Trail = new TextBlock {
			Text = Todo.I18n("軌跡檢視尚未實作"),
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};
		Trail.IsVisible(Vm, x => x.IsTrailTab);
		Body.Children.Add(Trail);
		_ViewChat.IsVisible(Vm, x => x.IsChatTab);

		var Status = MkBottomStatus(Vm);
		Grid.SetRow(Header, 0);
		Grid.SetRow(Tabs, 1);
		Grid.SetRow(Body, 2);
		Grid.SetRow(Status, 3);
		Main.Children.Add(Header);
		Main.Children.Add(Tabs);
		Main.Children.Add(Body);
		Main.Children.Add(Status);
		return Main;
	}

	public partial Control MkHeader(VmMain Vm) {
		var Bar = new Grid {
			Height = AppTheme.HeaderHeight,
			Background = AppTheme.WindowBg,
			Margin = new Thickness(16, 0, 16, 0),
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Title = new TextBlock {
			FontSize = AppTheme.FontLarge,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		Title.Text(Vm, x => x.TitleText);

		var Caps = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VAlign.Center };
		Border MkCap(TextBlock Text) {
			return new Border {
				Background = AppTheme.CapsuleBg,
				CornerRadius = new CornerRadius(0),
				Padding = new Thickness(8, 3),
				Child = Text,
			};
		}
		TextBlock MkCapText() {
			return new TextBlock {
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
			};
		}
		var Perm = MkCapText();
		Perm.Text(Vm, x => x.PermText);
		var Sub = MkCapText();
		Sub.Text(Vm, x => x.SubagentText);
		var Job = MkCapText();
		Job.Text(Vm, x => x.JobText);
		var Quota = MkCapText();
		Quota.Text(Vm, x => x.QuotaText);
		Caps.Children.Add(MkCap(Perm));
		Caps.Children.Add(MkCap(Sub));
		Caps.Children.Add(MkCap(Job));
		Caps.Children.Add(MkCap(Quota));

		Grid.SetColumn(Title, 0);
		Grid.SetColumn(Caps, 1);
		Bar.Children.Add(Title);
		Bar.Children.Add(Caps);
		return Bar;
	}

	public partial Control MkTabs(VmMain Vm) {
		var Bar = new Grid {
			Height = AppTheme.TabHeight,
			Margin = new Thickness(16, 0, 0, 0),
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		Control MkTab(str Name, bool Chat) {
			var Label = new TextBlock {
				Text = Todo.I18n(Name),
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextMuted,
				VerticalAlignment = VAlign.Center,
				HorizontalAlignment = HAlign.Center,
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
			Stack.Children.Add(Label);
			Stack.Children.Add(Ind);

			var Btn = new Button {
				Content = Stack,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0),
				CornerRadius = new CornerRadius(0),
				Padding = new Thickness(16, 0),
				Height = AppTheme.TabHeight,
			};
			Btn.OnClick(_ => Vm.SelectTab(Name));
			return Btn;
		}

		var ChatTab = MkTab("對話", Chat: true);
		var TrailTab = MkTab("軌跡", Chat: false);
		Grid.SetColumn(ChatTab, 0);
		Grid.SetColumn(TrailTab, 1);
		Bar.Children.Add(ChatTab);
		Bar.Children.Add(TrailTab);
		return Bar;
	}

	public partial Control MkBottomStatus(VmMain Vm) {
		var Bar = new Grid {
			Height = AppTheme.StatusHeight,
			Background = AppTheme.PanelBg,
			Margin = new Thickness(16, 0, 0, 0),
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Left = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Left.Text(Vm, x => x.StatusText);

		var Right = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 16, 0),
		};
		Right.Text(Vm, x => x.PermText);

		Grid.SetColumn(Left, 0);
		Grid.SetColumn(Right, 1);
		Bar.Children.Add(Left);
		Bar.Children.Add(Right);
		return Bar;
	}
}
