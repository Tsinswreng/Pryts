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

		// 2: 清單。外層 ScrollViewer 負責「內容超過高度時仍可滾動」；
		//    ListBox 的內部滾動區只保留虛擬化，不另外顯示滾動條。
		var List = new ListBox {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
		};
		_ListSessions = List;
		List.ItemsSource(Vm, x => x.Sessions);
		List.SelectedItem(Vm, x => x.Selected, BindingMode.TwoWay);
		List.ItemTemplate(new FuncDataTemplate<SessMeta>((Item, _) => {
			if (Item is null) {
				return null;
			}

			var TitleText = string.IsNullOrWhiteSpace(Item.Title) ? Item.Id : Item.Title;
			var Title = new TextBlock {
				Text = TitleText,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			var Sub = new TextBlock {
				Text = Item.Cwd,
				FontSize = AppTheme.FontSmall,
				Foreground = AppTheme.TextMuted,
				TextTrimming = TextTrimming.CharacterEllipsis,
			};
			return new StackPanel {
				Spacing = 2,
				Margin = new Thickness(8, 6),
			}.Children(Title, Sub);
		}));

		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = List,
			Background = AppTheme.WindowBg,
		};

		// 3: 組裝。Rows 的 * 讓清單吃掉剩餘高度；View 本身撐滿父容器。
		Root.Rows("Auto,*")
			.Background(AppTheme.WindowBg)
			.Children(Header, Scroll);
		return Root;
	}
}
