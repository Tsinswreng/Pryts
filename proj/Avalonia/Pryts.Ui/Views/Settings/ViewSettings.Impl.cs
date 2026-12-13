namespace Pryts.Ui.Views.Settings;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;

// 實現文件：只放 ViewSettings 的函數實現，聲明見 ViewSettings.cs。
public partial class ViewSettings {
	public partial ViewSettings() {
		try {
			vm = Di.DiOrMk<VmSettings>();
		} catch (Exception) {
			vm = VmSettings.Mk();
		}
	}

	protected override partial obj Build(VmSettings Vm) {
		// 1: 標題與說明。說明用次要色，避免與欄位標籤搶注意力。
		var Header = new StackPanel {
			Spacing = 4,
			Margin = new Thickness(16, 16, 16, 8),
		};
		Header.Children.Add(new TextBlock {
			Text = Todo.I18n("設定"),
			FontSize = AppTheme.FontTitle,
			Foreground = AppTheme.TextPrimary,
		});
		Header.Children.Add(new TextBlock {
			Text = Todo.I18n("修改後按「保存」寫入配置檔。"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		});

		// 2: 表單。每一列都是「標籤 ＋ 輸入控件」，寬度撐滿。
		var Form = new StackPanel {
			Spacing = 10,
			Margin = new Thickness(16, 8),
		};

		var TxtModel = new TextBox();
		_TxtModel = TxtModel;
		TxtModel.Text(Vm, x => x.Model, BindingMode.TwoWay);
		Form.Children.Add(Field(Todo.I18n("模型"), TxtModel));

		var TxtApiKey = new TextBox {
			PasswordChar = '●',
		};
		_TxtApiKey = TxtApiKey;
		TxtApiKey.Text(Vm, x => x.ApiKey, BindingMode.TwoWay);
		Form.Children.Add(Field(Todo.I18n("API 金鑰"), TxtApiKey));

		var TxtCwd = new TextBox {
			PlaceholderText = Todo.I18n("留空表示用應用儲存區"),
		};
		_TxtCwd = TxtCwd;
		TxtCwd.Text(Vm, x => x.Cwd, BindingMode.TwoWay);
		Form.Children.Add(Field(Todo.I18n("工作目錄"), TxtCwd));

		var ChkReadOnly = new CheckBox {
			Content = Todo.I18n("只讀模式（禁止寫檔、改檔與執行命令）"),
			Foreground = AppTheme.TextPrimary,
		};
		_ChkReadOnly = ChkReadOnly;
		ChkReadOnly.IsChecked(Vm, x => x.IsReadOnly, BindingMode.TwoWay);
		Form.Children.Add(ChkReadOnly);

		// MCP 伺服器：只讀顯示，避免設定頁與 MCP 啟動接線各改一份設定。
		var McpLabel = new TextBlock {
			Text = Todo.I18n("MCP 伺服器（只讀）"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		};
		var McpText = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
		};
		_TxtMcpServers = McpText;
		McpText.Text(Vm, x => x.McpServersText);
		Form.Children.Add(McpLabel);
		Form.Children.Add(new Border {
			Background = AppTheme.InputBg,
			Padding = new Thickness(8, 6),
			Child = McpText,
		});

		var Scroll = new ScrollViewer {
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = Form,
			Background = AppTheme.WindowBg,
		};

		// 3: 按鈕列：保存、關閉。兩顆按鈕等寬撐滿，中間無空隙。
		var Buttons = new Grid {
			Margin = new Thickness(0),
		};
		Buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Buttons.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

		var BtnSave = new Button()
			.OnClick(_ => Vm.Save())
			.Content(Todo.I18n("保存"));
		var BtnClose = new Button()
			.OnClick(_ => CloseWindow())
			.Content(Todo.I18n("關閉"));
		Grid.SetColumn(BtnSave, 0);
		Grid.SetColumn(BtnClose, 1);
		Buttons.Children.Add(BtnSave);
		Buttons.Children.Add(BtnClose);

		// 4: 底部狀態列，顯示保存結果。
		var Status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			Margin = new Thickness(16, 6, 16, 10),
		};
		_TxtStatus = Status;
		Status.Text(Vm, x => x.StatusText);

		var Footer = new StackGrid(IsRow: true);
		Footer.Rows("Auto,Auto").Children(Buttons, Status);

		Root.Rows("Auto,*,Auto")
			.Background(AppTheme.WindowBg)
			.Children(Header, Scroll, Footer);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		Vm.LoadFromCfg();
	}

	private static partial Control Field(str Label, Control Input) {
		var Panel = new StackPanel {
			Spacing = 4,
		};
		Panel.Children.Add(new TextBlock {
			Text = Label,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
		});
		Panel.Children.Add(Input);
		Input.HorizontalAlignment = HorizontalAlignment.Stretch;
		return Panel;
	}

	public partial void CloseWindow() {
		var Window = TopLevel.GetTopLevel(this) as Window;
		Window?.Close();
	}
}
