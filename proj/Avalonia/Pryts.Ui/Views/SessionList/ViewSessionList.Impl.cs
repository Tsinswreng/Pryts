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
			Margin = new Thickness(12, 10, 12, 6),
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

		// 3: 清單。外層 ScrollViewer 負責「內容超過高度時仍可滾動」；
		//    ListBox 的內部滾動區只保留虛擬化，不另外顯示滾動條。
		var List = new ListBox {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
		};
		_ListSessions = List;
		List.ItemsSource(Vm, x => x.Sessions);
		List.SelectedItem(Vm, x => x.Selected, BindingMode.TwoWay);
		List.SelectionChanged += (_, _) => UpdateDeleteButtons(Vm);

		_DeleteButtons.Clear();
		List.ItemTemplate(new FuncDataTemplate<SessMeta>((Item, _) => {
			if (Item is null) {
				return null;
			}

			var TitleText = string.IsNullOrWhiteSpace(Item.Title) ? Item.Id : Item.Title;
			var TitleBlock = new TextBlock {
				Text = TitleText,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				TextWrapping = TextWrapping.NoWrap,
				TextTrimming = TextTrimming.CharacterEllipsis,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				VerticalAlignment = VAlign.Center,
			};
			var TimeBlock = new TextBlock {
				Text = FormatTime(Item.UpdatedAt == 0 ? Item.CreatedAt : Item.UpdatedAt),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextWrapping = TextWrapping.NoWrap,
				TextTrimming = TextTrimming.CharacterEllipsis,
				HorizontalAlignment = HorizontalAlignment.Stretch,
			};
			var Left = new StackPanel {
				Spacing = 3,
				VerticalAlignment = VAlign.Center,
				HorizontalAlignment = HorizontalAlignment.Stretch,
			}.Children(TitleBlock, TimeBlock);

			var BtnDelete = new Button {
				Content = Todo.I18n("刪除"),
				FontSize = AppTheme.FontSmall,
				Padding = new Thickness(8, 4),
				MinHeight = 28,
				VerticalAlignment = VAlign.Center,
				HorizontalAlignment = HorizontalAlignment.Stretch,
				IsVisible = Vm.Selected?.Id == Item.Id,
			};
			BtnDelete.OnClick(_ => Vm.RequestDelete(Item));
			_DeleteButtons[Item.Id] = BtnDelete;

			var Row = new Grid {
				Margin = AppTheme.SessionRowMargin,
				Height = AppTheme.SessionRowHeight,
			};
			Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
			Grid.SetColumn(Left, 0);
			Grid.SetColumn(BtnDelete, 1);
			Row.Children.Add(Left);
			Row.Children.Add(BtnDelete);

			// 刪除按鈕只在 hover 或選中時出現，避免每一列都掛一顆按鈕搶視覺。
			Row.PointerEntered += (_, _) => BtnDelete.IsVisible = true;
			Row.PointerExited += (_, _) => BtnDelete.IsVisible = Vm.Selected?.Id == Item.Id;
			return Row;
		}));

		// 4: 空狀態。清單為空時在中央給出下一步，而不是一片空白。
		var Empty = new StackPanel {
			Spacing = 8,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
		}.Children(
			new TextBlock {
				Text = Todo.I18n("還沒有會話"),
				FontSize = AppTheme.FontSubTitle,
				Foreground = AppTheme.TextPrimary,
				HorizontalAlignment = HorizontalAlignment.Center,
			},
			new TextBlock {
				Text = Todo.I18n("點左上「新建會話」開始"),
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				HorizontalAlignment = HorizontalAlignment.Center,
			}
		);
		Empty.IsVisible(Vm, x => x.IsEmpty);

		var ListHost = new Grid();
		ListHost.Children.Add(List);
		ListHost.Children.Add(Empty);

		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = ListHost,
			Background = AppTheme.WindowBg,
		};

		// 5: 組裝。Rows 的 * 讓清單吃掉剩餘高度；View 本身撐滿父容器。
		Root.Rows("Auto,Auto,*")
			.Background(AppTheme.WindowBg)
			.Children(Header, ConfirmPanel, Scroll);
		return Root;
	}

	[Doc("依當前選中項更新每列刪除按鈕的可見性。")]
	private partial void UpdateDeleteButtons(VmSessionList Vm) {
		foreach (var (Id, Button) in _DeleteButtons) {
			Button.IsVisible = Vm.Selected?.Id == Id;
		}
	}

	[Doc("把 Unix 毫秒格式化成兩行佈局用的本地時間；0 或非法值回空串。")]
	private static partial str FormatTime(i64 Ms) {
		if (Ms <= 0) {
			return "";
		}
		try {
			return DateTimeOffset.FromUnixTimeMilliseconds(Ms)
				.ToLocalTime()
				.ToString("yyyy-MM-dd HH:mm");
		} catch (ArgumentOutOfRangeException) {
			return "";
		}
	}
}
