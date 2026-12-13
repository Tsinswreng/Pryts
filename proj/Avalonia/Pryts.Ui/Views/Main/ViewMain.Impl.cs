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
		// 1: 接上 Vm 的通知。事件裡只做視圖層的事（同步集合、開對話區），不反向呼叫業務。
		Vm.SessionsChanged = SyncSessions;
		Vm.SessionActivated = SessId => _ViewChat?.Vm.OpenSession(SessId);

		// 2: 頂欄釘上、狀態列釘下、內容填滿剩餘高度。
		//    用 DockPanel 而不是 Grid：內容的 desired height 再大，也不會把狀態列擠出視窗。
		var Top = MkTopBar(Vm);
		var Status = MkStatusBar(Vm);
		var Content = MkContent(Vm);
		DockPanel.SetDock(Top, Dock.Top);
		DockPanel.SetDock(Status, Dock.Bottom);
		Root.Background = AppTheme.WindowBg;
		Root.Children.Add(Top);
		Root.Children.Add(Status);
		Root.Children.Add(Content);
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
