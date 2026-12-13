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

		// 2: 三列：頂欄、內容、狀態列。內容用 * 吃掉剩餘高度。
		Root.Rows("Auto,*,Auto")
			.Background(AppTheme.WindowBg)
			.Children(
				MkTopBar(Vm),
				MkContent(Vm),
				MkStatusBar(Vm)
			);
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
			})
			.Content(Todo.I18n("新建會話"));
		var ModelLabel = new TextBlock {
			Text = Todo.I18n("模型"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 6, 0),
		};
		var CmbModel = new ComboBox {
			MinWidth = 180,
			VerticalAlignment = VAlign.Center,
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
			});
		BtnPerm.Content(Vm, x => x.PermText);
		var BtnSettings = new Button()
			.With(B => {
				_BtnSettings = B;
				B.Classes.Add(Cls.BarBtn);
				B.OnClick(_ => OpenSettings());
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
		// 1: 左側固定寬度（240），右側吃掉剩餘寬度。窄視窗時左側仍可讀。
		var Content = new Grid {
			Background = AppTheme.WindowBg,
		};
		Content.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(260, GridUnitType.Pixel)));
		Content.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		// 2: 兩個子視圖各自解析自己的 Vm；主視圖只負責接線與擺放。
		_ViewSessions = new ViewSessionList();
		_ViewChat = new ViewChat();
		_ViewSessions.Vm.OnOpen = Meta => Vm.ActivateSession(Meta);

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
			Background = AppTheme.PanelBg,
		};
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		// 待辦摘要：只讀，放左側；沒有待辦時是空串，不佔寬度。
		var Todo = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = 480,
			MaxHeight = 120,
			Margin = new Thickness(12, 4, 12, 4),
		};
		_TxtTodo = Todo;
		Todo.Text(Vm, x => x.TodoText);

		var Status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 12, 0),
		};
		_TxtStatus = Status;
		Status.Text(Vm, x => x.StatusText);

		var Perm = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 12, 0),
		};
		Perm.Text(Vm, x => x.PermText);

		Grid.SetColumn(Todo, 0);
		Grid.SetColumn(Status, 1);
		Grid.SetColumn(Perm, 2);
		Bar.Children.Add(Todo);
		Bar.Children.Add(Status);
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
		List.StatusText = Todo.I18n($"共 {List.Sessions.Count} 個會話");

		// 2: 保持選中項。`SelectSilently` 不觸發 `OnOpen`，避免開啟兩次對話區。
		if (Vm.SelectedSession is not null) {
			List.SelectSilently(Vm.SelectedSession.Id);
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
