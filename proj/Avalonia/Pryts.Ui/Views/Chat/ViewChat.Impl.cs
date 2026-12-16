namespace Pryts.Ui.Views.Chat;

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Markup.Declarative;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Platform.Storage;
using Pryts.Core.Llm;
using Tsinswreng.Avln.Grid;

using Vm = VmChat;

// 實現文件：只放 ViewChat 的函數實現，聲明見 ViewChat.cs。
public partial class ViewChat {

	public partial ViewChat() {
		// 1: Vm 由容器的門面解析；容器未註冊 VmChat 時退回 Mk()，它自己會再試著取 IAgentSvc。
		vm = Di.DiOrMk<Vm>();

		// 2: 把 UI 線程調度器交給 Vm。Vm 本身不引用 Dispatcher，測試與無界面預覽就不必啟動 Avalonia。
		vm.PostToUi = Act => Avalonia.Threading.Dispatcher.UIThread.Post(Act);
		vm.IsOnUi = () => Avalonia.Threading.Dispatcher.UIThread.CheckAccess();

		// 3: 新增消息時把清單滾到最新一項。
		vm.ItemsChanged = ScrollToEnd;

		// 4: 主題只在第一個視圖建立時套用一次；獨立預覽本視圖時也保證有深色底與無圓角。
		AppTheme.EnsureApplied();
	}

	[Doc("本視圖的 ViewModel；操作列要呼叫它的命令。由 Build 賦值。")]
	VmChat? _Vm;

	protected override partial obj Build(Vm Vm) {
		_Vm = Vm;
		Root.RowDefinitions = new RowDefinitions("Auto,*,Auto");
		Root.Background = AppTheme.WindowBg;
		Root.Children(
			MkTodoPanel(Vm),
			MkTranscript(Vm),
			MkInputArea(Vm)
		);
		return Root;
	}

	protected override partial void OnAfterInitialized() {
		// 開場把焦點放在輸入框：進到對話區就能直接打字。
		_InputBox?.Focus();
	}

	public partial Control MkTodoPanel(Vm Vm) {
		// 1: 標頭：左邊是「待辦 1/3」，右邊是可折疊的切換鈕。
		var Header = new Grid();
		Header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Title = new TextBlock {
			FontSize = AppTheme.FontSubTitle,
			Foreground = AppTheme.TextPrimary,
			VerticalAlignment = VAlign.Center,
		};
		Title.Text(Vm, x => x.TodoTitle);

		var Toggle = new Button()
			.With(B => {
				B.OnClick(_ => Vm.ToggleTodo());
			})
			.Content(Todo.I18n("展開／收起"));

		Grid.SetColumn(Title, 0);
		Grid.SetColumn(Toggle, 1);
		Header.Children.Add(Title);
		Header.Children.Add(Toggle);

		// 2: 清單本體。唯讀文字，沒有勾選框；項目多時由內層 ScrollViewer 滾動。
		var List = new ItemsControl();
		List.ItemsSource(Vm, x => x.Todos);
		List.ItemTemplate(new FuncDataTemplate<VmChatTodoItem>((Item, _) => {
			if (Item is null) {
				return null;
			}
			var Mark = new TextBlock {
				FontSize = AppTheme.FontNormal,
				VerticalAlignment = VAlign.Top,
				MinWidth = 18,
			};
			Mark.Text(Item, x => x.Mark);
			Mark.Foreground(Item, x => x.MarkBrush);

			var Text = new TextBlock {
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
				TextWrapping = TextWrapping.Wrap,
			};
			Text.Text(Item, x => x.Text);

			return new StackPanel {
				Orientation = Orientation.Horizontal,
				Spacing = 6,
				Margin = new Thickness(0, 1),
			}.Children(Mark, Text);
		}));

		var Scroll = new ScrollViewer {
			MaxHeight = 160,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = List,
		};
		Scroll.IsVisible(Vm, x => x.TodoExpanded);

		var Stack = new StackPanel { Spacing = 4 };
		Stack.Children.Add(Header);
		Stack.Children.Add(Scroll);

		var Panel = new Border {
			Background = ChatStyles.ToolCardBg,
			BorderBrush = ChatStyles.ToolCardBorder,
			BorderThickness = new Thickness(1),
			Padding = ChatStyles.CardPadding,
			Margin = new Thickness(12, 8, 12, 0),
			Child = Stack,
		};
		// 沒有待辦時整區收起，不佔高度。
		Panel.IsVisible(Vm, x => x.HasTodos);
		return Panel;
	}

	public partial Control MkTranscript(Vm Vm) {
		var List = new ListBox {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0),
			// 選中一則訊息沒有語義；稍後把選中項清掉，避免整列反白。
			SelectionMode = SelectionMode.Single,
		};
		List.Classes.Add(Cls.Transcript);
		_ListTranscript = List;

		// 讓每一列的容器撐滿寬度：氣泡才能靠左右對齊，文字也才有正確的換行寬度。
		List.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) {
			Setters = {
				new Setter(TemplatedControl.PaddingProperty, new Thickness(0)),
				new Setter(Layoutable.MarginProperty, new Thickness(0)),
				new Setter(ContentControl.HorizontalContentAlignmentProperty, HAlign.Stretch),
				new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent),
				new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)),
			},
		});

		List.ItemsSource(Vm, x => x.Items);
		List.ItemTemplate(new FuncDataTemplate<VmChatItem>((Item, _) => {
			// 虛擬化回收容器時模板會被以 null 呼叫；判空後回 null 是約定。
			if (Item is null) {
				return null;
			}
			return MkItem(Item);
		}));
		List.SelectionChanged += (_, _) => {
			if (List.SelectedItem is not null) {
				List.SelectedItem = null;
			}
		};

		// 清單自己就是滾動容器；水平方向不需要滾動條，文字會換行。
		ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
		ScrollViewer.SetVerticalScrollBarVisibility(List, ScrollBarVisibility.Auto);
		List.ClipToBounds = true;

		// 追蹤「是否停在底部」。只有本來就在底部時，新增訊息才跟著滾；
		// 使用者往上翻閱歷史時不會被硬拽回來。
		List.AttachedToVisualTree += (_, _) => {
			var Sv = List.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
			if (Sv is null) {
				return;
			}
			_TranscriptScroll = Sv;
			Sv.ScrollChanged += (_, _) => {
				_AtBottom = Sv.Offset.Y + Sv.Viewport.Height >= Sv.Extent.Height - 8;
			};
		};
		return List;
	}

	public partial Control MkInputArea(Vm Vm) {
		// 一張撐滿寬的輸入卡片：上面是多行輸入，下面左「+」與權限、右用量與發送。
		var Card = new Grid {
			Background = AppTheme.CardBg,
			Margin = new Thickness(16, 6, 16, 12),
			MaxWidth = ChatStyles.ContentMaxWidth,
			HorizontalAlignment = HAlign.Stretch,
			MinHeight = 96,
		};
		Card.RowDefinitions = new RowDefinitions("*,Auto");

		var Box = new TextBox {
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			MinHeight = 48,
			MaxHeight = 140,
			Padding = new Thickness(4, 6, 4, 6),
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Foreground = AppTheme.TextPrimary,
			VerticalContentAlignment = VAlign.Top,
			PlaceholderText = Todo.I18n("發送訊息或建立任務，/ 呼叫指令，@ 檔案"),
		};
		_InputBox = Box;
		Box.Text(Vm, x => x.InputText, BindingMode.TwoWay);
		Box.OnKeyDown(OnInputKeyDown);

		// 六欄: ＋ ｜ 權限 ｜ *（用量靠右, 可壓縮）｜ 模型 ｜ 送出 ｜ 停止。
		// 用量放 Star 欄並允許省略, 視窗變窄時先讓它縮, 而不是把後面的模型與送出擠出畫面。
		var Bottom = new Grid { Margin = new Thickness(0, 6, 0, 0) };
		Bottom.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bottom.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bottom.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Bottom.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bottom.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Bottom.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Attach = new Button {
			Content = Todo.I18n("＋"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Width = 32,
			Height = 28,
			Padding = new Thickness(0),
			HorizontalContentAlignment = HAlign.Center,
		};
		_BtnAttach = Attach;
		Attach.OnClick(_ => PickImages());

		var Perm = new Button {
			Background = Brushes.Transparent,
			Foreground = AppTheme.TextMuted,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Height = 28,
			Padding = new Thickness(8, 0),
		};
		Perm.Content(new TextBlock().Text(Vm, x => x.PermDisplay));
		var PermMenu = new MenuFlyout();
		var FullItem = new MenuItem { Header = Todo.I18n("完全權限") };
		FullItem.OnClick(_ => Vm.RunPermAsync("full", default));
		var RoItem = new MenuItem { Header = Todo.I18n("只讀模式") };
		RoItem.OnClick(_ => Vm.RunPermAsync("readonly", default));
		PermMenu.Items.Add(FullItem);
		PermMenu.Items.Add(RoItem);
		Perm.Flyout = PermMenu;

		var Metrics = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			HorizontalAlignment = HAlign.Right,
			Margin = new Thickness(8, 0),
			TextTrimming = TextTrimming.CharacterEllipsis,
			MaxWidth = 320,
		};
		Metrics.Text(Vm, x => x.UsageText);

		// 送出是主動作: 方塊主色按鈕, 只放箭頭, 高度與左側按鈕對齊。
		var Send = new Button {
			Content = "↑",
			Background = AppTheme.Accent,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Width = 32,
			Height = 28,
			Padding = new Thickness(0),
			HorizontalContentAlignment = HAlign.Center,
		};
		_BtnSend = Send;
		Send.OnClick(_ => Vm.Send());
		Send.IsEnabled(Vm, x => x.CanSend);

		var Stop = new Button {
			Content = Todo.I18n("停止"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Height = 28,
			Padding = new Thickness(10, 0),
			Margin = new Thickness(8, 0, 0, 0),
		};
		_BtnStop = Stop;
		Stop.OnClick(_ => Vm.Stop());
		Stop.IsVisible(Vm, x => x.CanStop);

		var ModelCombo = new ComboBox {
			MinWidth = 170,
			MaxWidth = 260,
			Height = 28,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Margin = new Thickness(8, 0),
			PlaceholderText = Todo.I18n("未配置模型"),
		};
		ModelCombo.ItemsSource(Vm, x => x.Models);
		ModelCombo.SelectedItem(Vm, x => x.SelectedModel, BindingMode.TwoWay);
		ModelCombo.ItemTemplate(new Avalonia.Controls.Templates.FuncDataTemplate<ModelEntry>((Item, _) => {
			if (Item is null) {
				return null;
			}
			return new TextBlock {
				Text = str.IsNullOrWhiteSpace(Item.Name) ? Item.Id : Item.Name,
				FontSize = AppTheme.FontNormal,
				Foreground = AppTheme.TextPrimary,
			};
		}));
		ToolTip.SetTip(ModelCombo, Todo.I18n("在設定頁的 Models 填入模型清單（JSON 陣列，每項含 Id／Name）"));
		ModelCombo.IsVisible(Vm, x => x.HasModels);
		var NoModel = new TextBlock {
			Text = Todo.I18n("未配置模型"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(8, 0),
		};
		NoModel.IsVisible(Vm, x => !x.HasModels);
		Grid.SetColumn(NoModel, 3);
		ToolTip.SetTip(NoModel, Todo.I18n("在設定頁的 Models 填入模型清單（JSON 陣列，每項含 Id／Name）"));

		Grid.SetColumn(Attach, 0);
		Grid.SetColumn(Perm, 1);
		Grid.SetColumn(ModelCombo, 3);
		Grid.SetColumn(Send, 4);
		Grid.SetColumn(Stop, 5);
		Bottom.Children.Add(Attach);
		Bottom.Children.Add(Perm);
		Bottom.Children.Add(ModelCombo);
		Bottom.Children.Add(NoModel);
		Bottom.Children.Add(Send);
		Bottom.Children.Add(Stop);

		var Hint = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(4, 2, 4, 0),
		};
		Hint.Text(Vm, x => x.InputHint);
		Hint.IsVisible(Vm, x => x.HasInputHint);
		var Cont = new Grid();
		Cont.RowDefinitions = new RowDefinitions("Auto,Auto,Auto");
		Grid.SetRow(Hint, 0);
		Grid.SetRow(Box, 1);
		Grid.SetRow(Bottom, 2);
		Cont.Children.Add(Hint);
		Cont.Children.Add(Box);
		Cont.Children.Add(Bottom);
		Grid.SetRow(Cont, 0);
		Card.RowDefinitions = new RowDefinitions("*");
		Card.Children.Clear();
		Card.Children.Add(Cont);
		return new Border {
			Background = Brushes.Transparent,
			Child = Card,
		};
	}

	public partial Control MkItem(VmChatItem Item) {
		// 每項自帶上下間距；外層不再加 Margin，虛擬化時才不會出現雙倍間距。
		Control Inner = Item switch {
			VmChatUserItem User => MkUserBubble(User),
			VmChatAssistantItem Assistant => MkAssistantBubble(Assistant),
			VmChatToolItem Tool => MkToolCard(Tool),
			VmChatErrItem Err => MkErrBox(Err),
			VmChatInfoItem Info => MkInfoLine(Info),
			VmChatProcessItem Process => MkProcessRow(Process),
			_ => new TextBlock { Text = "" },
		};

		// 用戶靠右、助手與工具靠左；用「85%／15%」兩欄限制氣泡寬度，
		// 不寫死像素，窄視窗也不會溢出。
		var Row = new Grid();
		if (Item is VmChatUserItem) {
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1 - ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Grid.SetColumn(Inner, 1);
			// 撐滿 85% 欄位：短訊息也與長訊息同寬，左右陣營才對稱。
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		else if (Item is VmChatAssistantItem) {
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1 - ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Grid.SetColumn(Inner, 0);
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		else if (Item is VmChatInfoItem) {
			// 系統提示是整列的一行灰字，不當成對話氣泡。
		}
		else {
			// 工具與錯誤行不吃 80% 欄位：整列撐滿，右緣與對話區內距對齊。
			Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		Row.Children.Add(Inner);

		// 一條訊息內的思考、正文、工具、操作列要讀成一塊: 它們之間只留 2px,
		// 真正的段距放在用戶訊息與助手正文之前。全部用同一個 ItemMargin 時,
		// 每個附屬行上下各 8px, 一條訊息會看起來像三條。
		var Margin = Item switch {
			VmChatUserItem => new Thickness(16, 14, 16, 6),
			VmChatAssistantItem => new Thickness(16, 10, 16, 2),
			VmChatToolItem => new Thickness(16, 2, 16, 2),
			VmChatErrItem => new Thickness(16, 6, 16, 6),
			_ => new Thickness(16, 2, 16, 2),
		};
		var Box = new Border {
			Margin = Margin,
			MaxWidth = ChatStyles.ContentMaxWidth,
			// 內容置中: dsh 的對話是一條固定寬度的閱讀欄, 不是鋪滿整個視窗。
			HorizontalAlignment = HAlign.Stretch,
			Child = Row,
		};
		// 折疊收起時整行不占位；過程摘要行本身不折疊。
		if (Item is VmChatToolItem) {
			Box.IsVisible(Item, x => x.ShowRow);
		}
		return Box;
	}

	[Doc("""
	一輪的過程摘要行：一條 33 高的按鈕，底部 0.5px 線，點一下展開或收起該輪過程。

	*為何不是普通文字*: 它是這一輪唯一的折疊開關，整行可點比只點箭頭好按；
	這與 dsh 的 TurnProcessNodeView 一致。
	""")]
	public partial Control MkProcessRow(VmChatProcessItem Item) {
		var Label = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		Label.Text(Item, x => x.Label);
		var Arrow = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Arrow.Text(Item, x => x.Glyph);
		var Row = new Grid {
			MinHeight = 33,
			ColumnDefinitions = new ColumnDefinitions("*,Auto"),
		};
		Grid.SetColumn(Label, 0);
		Grid.SetColumn(Arrow, 1);
		Row.Children.Add(Label);
		Row.Children.Add(Arrow);
		var Btn = new Button {
			Content = Row,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0, 0, 0, 0.5),
			BorderBrush = ChatStyles.ToolCardBorder,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(0),
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Stretch,
			Cursor = new Cursor(StandardCursorType.Hand),
		};
		Btn.OnClick(_ => _Vm?.ToggleProcess(Item));
		return Btn;
	}

	public partial Control MkUserBubble(VmChatUserItem Item) {
		var Stack = new StackPanel { Spacing = 4 };

		// 訊息是使用者要複製的東西; 用 SelectableTextBlock, 不可選取等於只能看不能帶走。
		var Text = new SelectableTextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
		};
		Text.Text(Item, x => x.WrappedText);

		var Note = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = ChatStyles.ThinkingFg,
		};
		Note.Text(Item, x => x.ImageNote);
		Note.IsVisible(Item, x => x.HasImages);

		var Display = new StackPanel { Spacing = 4 };
		Display.IsVisible(Item, x => x.ShowDisplay);
		Display.Children.Add(Text);
		Display.Children.Add(Note);
		Display.Children.Add(MkMsgFooter(Item.Text, false, Item));

		// 就地編輯：原文字帶入，游標在末端；儲存才截斷重送，取消恢復原樣。
		var Editor = new TextBox {
			TextWrapping = TextWrapping.Wrap,
			AcceptsReturn = true,
			MinHeight = 40,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(6),
		};
		Editor.Text(Item, x => x.EditText, BindingMode.TwoWay);
		Editor.IsVisible(Item, x => x.IsEditing);
		Editor.AttachedToVisualTree += (_, _) => Editor.Focus();

		var Save = new Button {
			Content = Todo.I18n("儲存"),
			Background = AppTheme.Accent,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Height = 26,
			Padding = new Thickness(10, 0),
		};
		Save.OnClick(_ => _Vm?.CommitEdit(Item));
		var Cancel = new Button {
			Content = Todo.I18n("取消"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Height = 26,
			Padding = new Thickness(10, 0),
			Margin = new Thickness(6, 0, 0, 0),
		};
		Cancel.OnClick(_ => _Vm?.CancelEdit(Item));
		var EditBar = new StackPanel { Orientation = Orientation.Horizontal };
		EditBar.Children.Add(Save);
		EditBar.Children.Add(Cancel);
		EditBar.IsVisible(Item, x => x.IsEditing);

		Stack.Children.Add(Display);
		Stack.Children.Add(Editor);
		Stack.Children.Add(EditBar);
		return new Border {
			Background = ChatStyles.BubbleUserBg,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.BubblePadding,
			HorizontalAlignment = HAlign.Stretch,
			MaxWidth = 560,
			Child = Stack,
		};
	}

	public partial Control MkAssistantBubble(VmChatAssistantItem Item) {
		// 组内行距要小: 思考、正文、操作列是同一條回覆的一部分, 不是三段訊息。
		var Stack = new StackPanel { Spacing = 2 };
		Stack.Children.Add(MkThinking(Item));

		var Text = new SelectableTextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
		};
		Text.Text(Item, x => x.WrappedText);
		// 沒有正文時不要留一個空行的高度; 只在真的有文字時才佔位。
		Text.IsVisible(Item, x => x.HasBody);

		// 串流游標：只有串流中才出現，提示「還在長」。
		var Mark = new TextBlock {
			Text = "▍",
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.Accent,
		};
		Mark.IsVisible(Item, x => x.IsStreaming);

		Stack.Children.Add(Text);
		Stack.Children.Add(Mark);
		Stack.Children.Add(MkMsgFooter(Item.Text, true, Item));
		// 助手正文不再套框: DSH 的行形態是「文字直接排在行裡」, 只有用戶訊息才有底色。
		return new Border {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0, 2, 0, 2),
			HorizontalAlignment = HAlign.Stretch,
			Child = Stack,
		};
	}

	public partial Control MkThinking(VmChatAssistantItem Item) {
		// 1: 標題列：一行小字，點一下就展開／收起。默認收起，
		//    否則整段 reasoning 會把對話淹掉。
		var HeaderText = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = ChatStyles.ThinkingHeaderFg,
			TextWrapping = TextWrapping.NoWrap,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		HeaderText.Text(Item, x => x.ThinkingHeader);

		var Header = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0),
			MinHeight = 24,
			MaxHeight = 24,
			// 撐滿氣泡寬：標題只是一行字，但整列都可點，視覺上也不會縮成一個小方塊。
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Left,
			Cursor = new Cursor(StandardCursorType.Hand),
			Content = HeaderText,
		};
		Header.OnClick(_ => Item.ToggleThinking());
		Header.IsVisible(Item, x => x.HasThinking);

		// 2: 正文：小一號、次要色、斜體；只有展開時才在樹上佔位。
		var Body = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontSmall,
			Foreground = ChatStyles.ThinkingFg,
			FontStyle = FontStyle.Italic,
			Margin = new Thickness(0, 2, 0, 2),
		};
		Body.Text(Item, x => x.Thinking);
		Body.IsVisible(Item, x => x.ShowThinkingBody);

		var Stack = new StackPanel { Spacing = 2 };
		Stack.Children.Add(Header);
		Stack.Children.Add(Body);
		return Stack;
	}

	public partial Control MkToolCard(VmChatToolItem Item) {
		var Stack = new StackPanel { Spacing = 4 };

		// 1: 標頭：狀態色塊＋工具名置左，狀態文字／耗時／「參數」切換鈕置右。
		// 照 dsh 的過程行: 33 高、無卡片底、只有一條 0.5px 下邊線。
		var Head = new Grid {
			ColumnSpacing = 8,
			MinHeight = 33,
		};
		Head.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Head.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Head.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Head.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		Head.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Dot = new Border {
			Width = 8,
			Height = 8,
			CornerRadius = ChatStyles.ZeroRadius,
			VerticalAlignment = VAlign.Center,
		};
		Dot.Background(Item, x => x.StateBrush);

		var Name = new TextBlock {
			Text = Item.Name,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};

		var State = new TextBlock {
			FontSize = AppTheme.FontSmall,
			VerticalAlignment = VAlign.Center,
		};
		State.Text(Item, x => x.StateText);
		State.Foreground(Item, x => x.StateBrush);

		var Elapsed = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Elapsed.Text(Item, x => x.ElapsedText);
		Elapsed.IsVisible(Item, x => x.HasElapsed);

		// 單一折疊鈕: DSH 的行形態只有一個 chevron, 不是兩顆切換鈕。
		var Toggle = new Button()
			.With(B => {
				B.OnClick(_ => {
					Item.CardExpanded = !Item.CardExpanded;
					Item.ResultExpanded = Item.CardExpanded;
				});
				B.FontSize = AppTheme.FontSmall;
				B.Padding = new Thickness(8, 2, 8, 2);
				B.MinWidth = 32;
				B.Background = Brushes.Transparent;
				B.BorderThickness = new Thickness(0);
			});
		Toggle.Content(Item, x => x.HeaderGlyph);

		Grid.SetColumn(Dot, 0);
		Grid.SetColumn(Name, 1);
		Grid.SetColumn(State, 2);
		Grid.SetColumn(Elapsed, 3);
		Grid.SetColumn(Toggle, 4);
		Head.Children.Add(Dot);
		Head.Children.Add(Name);
		Head.Children.Add(State);
		Head.Children.Add(Elapsed);
		Head.Children.Add(Toggle);

		// 2: 參數區塊。等寬字、可折疊、超高時由內層 ScrollViewer 滾動。
		var ArgsText = new TextBlock {
			Text = Item.ArgsDisplay,
			FontFamily = ChatStyles.MonoFont,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
		};
		var ArgsScroll = new ScrollViewer {
			MaxHeight = ChatStyles.MaxToolBoxHeight,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Background = AppTheme.InputBg,
			Padding = new Thickness(6),
			Content = ArgsText,
		};
		ArgsScroll.IsVisible(Item, x => x.CardExpanded);

		// 3: 結果區塊。標題隨成敗改變，正文超長時截斷（全文仍在 Vm 裡，可複製）。
		var ResultHead = new Grid();
		ResultHead.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		ResultHead.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var ResultTitle = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		ResultTitle.Text(Item, x => x.ResultHeader);

		Grid.SetColumn(ResultTitle, 0);
		ResultHead.Children.Add(ResultTitle);
		ResultHead.IsVisible(Item, x => x.ShowBody);

		var ResultText = new SelectableTextBlock {
			FontFamily = ChatStyles.MonoFont,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextPrimary,
			TextWrapping = TextWrapping.Wrap,
		};
		ResultText.Text(Item, x => x.ResultDisplay);

		var ResultScroll = new ScrollViewer {
			MaxHeight = ChatStyles.MaxToolBoxHeight,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Background = AppTheme.InputBg,
			Padding = new Thickness(6),
			Content = ResultText,
		};
		ResultScroll.IsVisible(Item, x => x.ShowBody);

		Stack.Children.Add(Head);
		Stack.Children.Add(ArgsScroll);
		Stack.Children.Add(ResultHead);
		Stack.Children.Add(ResultScroll);

		return new Border {
			Background = Brushes.Transparent,
			BorderBrush = ChatStyles.ToolCardBorder,
			BorderThickness = new Thickness(0, 0, 0, 0.5),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(0, 0, 0, 2),
			HorizontalAlignment = HAlign.Stretch,
			Child = Stack,
		};
	}

	public partial Control MkErrBox(VmChatErrItem Item) {
		var Text = new TextBlock {
			Text = Item.Text,
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
		};
		return new Border {
			Background = ChatStyles.ErrBg,
			BorderBrush = ChatStyles.ErrBorder,
			BorderThickness = new Thickness(1),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.BubblePadding,
			HorizontalAlignment = HAlign.Stretch,
			Child = Text,
		};
	}

	public partial Control MkInfoLine(VmChatInfoItem Item) {
		// 系統提示只是一行小字：無邊框、次要色、靠左；不要做成灰色方塊，
		// 那看起來像錯誤或停用中的控件。
		return new TextBlock {
			Text = Item.Text,
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Left,
			Margin = new Thickness(0, 2, 0, 2),
			TextWrapping = TextWrapping.Wrap,
		};
	}

	public partial void ScrollToEnd() {
		var List = _ListTranscript;
		if (List is null || Vm.Items.Count == 0) {
			return;
		}
		// 使用者往上翻閱時不要把他拽回底部；只有原本就在底部才跟隨新訊息。
		if (!_AtBottom) {
			return;
		}
		// ScrollIntoView 會讓虛擬化面板把目標項實體化並滾到可見位置。
		List.ScrollIntoView(Vm.Items[^1]);
	}

	public partial void PickImages() {
		// 事件處理器不能 await；例外在異步本體裡已轉成畫面提示。
		_ = PickImagesAsync(default);
	}

	public partial async Task<nil> PickImagesAsync(CT Ct) {
		try {
			var Top = TopLevel.GetTopLevel(this);
			if (Top is null) {
				Vm.ReportErr(Todo.I18n("目前環境不支援選檔"));
				return NIL;
			}

			// 1: 開系統選檔。型別過濾只影響挑選體驗，真正的型別判斷仍以副檔名為準。
			var Files = await Top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions {
				Title = Todo.I18n("選擇圖片"),
				AllowMultiple = true,
				FileTypeFilter = [
					new FilePickerFileType(Todo.I18n("圖片")) {
						Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.gif"],
						MimeTypes = ["image/*"],
					},
				],
			});

			// 2: 逐張讀成 Base64。讀不到就跳過該張，不讓一張失敗毀掉整次選取。
			foreach (var File in Files) {
				Ct.ThrowIfCancellationRequested();
				var Local = File.TryGetLocalPath();
				if (str.IsNullOrWhiteSpace(Local)) {
					continue;
				}
				var Bytes = await System.IO.File.ReadAllBytesAsync(Local!, Ct);
				Vm.AddImage(new ImgIn {
					MediaType = MediaTypeOf(Local!),
					Base64 = Convert.ToBase64String(Bytes),
				});
			}
		}
		catch (OperationCanceledException) {
			// 使用者取消選檔：不是錯誤。
		}
		catch (Exception Ex) {
			Vm.ReportErr(Ex.Message);
		}
		return NIL;
	}

	public partial async Task<nil> TryPasteImageAsync(CT Ct) {
		try {
			var Top = TopLevel.GetTopLevel(this);
			if (Top is null) {
				return NIL;
			}
			var Clip = Top.Clipboard;
			if (Clip is null) {
				return NIL;
			}

			// 1: 先看剪貼板是不是檔案（檔案管理器複製圖片最常見）。
			var Files = await Clip.TryGetFilesAsync();
			if (Files is { Length: > 0 }) {
				foreach (var File in Files) {
					Ct.ThrowIfCancellationRequested();
					var Local = File.TryGetLocalPath();
					if (str.IsNullOrWhiteSpace(Local)) {
						continue;
					}
					var Bytes = await System.IO.File.ReadAllBytesAsync(Local!, Ct);
					Vm.AddImage(new ImgIn {
						MediaType = MediaTypeOf(Local!),
						Base64 = Convert.ToBase64String(Bytes),
					});
				}
				return NIL;
			}

			// 2: 再看有沒有位圖（截圖工具複製的通常是位圖）。轉成 PNG 再送。
			var Data = await Clip.TryGetDataAsync();
			if (Data is null) {
				return NIL;
			}
			using (Data as IDisposable) {
				var Bmp = await Data.TryGetValueAsync(DataFormat.Bitmap);
				if (Bmp is null) {
					return NIL;
				}
				using var Ms = new MemoryStream();
				// 明確指定 PNG：串流沒有副檔名可推格式，交給編碼器選項才不會依環境改變。
				Bmp.Save(Ms, new PngBitmapEncoderOptions());
				Vm.AddImage(new ImgIn {
					MediaType = "image/png",
					Base64 = Convert.ToBase64String(Ms.ToArray()),
				});
				Bmp.Dispose();
			}
		}
		catch (OperationCanceledException) {
			// 取消不是錯誤。
		}
		catch (Exception Ex) {
			Vm.ReportErr(Ex.Message);
		}
		return NIL;
	}

	public partial void OnInputKeyDown(KeyEventArgs E) {
		// 1: Enter 發送、Shift+Enter 換行。吃掉按鍵，免得輸入框自己又插入一個換行。
		if (E.Key == Key.Enter && !E.KeyModifiers.HasFlag(KeyModifiers.Shift)) {
			E.Handled = true;
			Vm.Send();
			return;
		}

		// 2: Ctrl+V：不一開始就攔截（文字貼上照常走），只在剪貼板有圖片時額外附加。
		if (E.Key == Key.V && E.KeyModifiers.HasFlag(KeyModifiers.Control)) {
			_ = TryPasteImageAsync(default);
		}
	}

	public static partial str MediaTypeOf(str Path) {
		var Ext = System.IO.Path.GetExtension(Path).ToLowerInvariant();
		return Ext switch {
			".png" => "image/png",
			".jpg" or ".jpeg" => "image/jpeg",
			".webp" => "image/webp",
			".gif" => "image/gif",
			_ => "image/png",
		};
	}

	[Doc("""
	訊息底部的操作列: 複製、編輯; 助手另有重新生成。

	*為何放這裡而不是每種氣泡各寫一份*: 兩種氣泡的操作一樣, 只差重新生成;
	抽成一個方法, 以後加「分支」之類的動作只改一處。
	*為何按鈕常駐但低調*: hover 才出現需要額外的樣式與命中測試;
	先用次要色小字, 視覺上不會搶正文。
	""")]
	public partial Control MkMsgFooter(str Text, bool IsAssistant, VmChatItem Item) {
		var Bar = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 4,
			Margin = new Thickness(0, 6, 0, 0),
		};
		// 編輯模式中整條操作列收起，避免誤按。
		Bar.IsVisible(Item, x => x.ShowDisplay);
		Bar.Children.Add(MkFootBtn(Todo.I18n("複製"), () => CopyText(Text)));
		// 助手沒有「編輯」：它走截斷重發，語義不同；只有用戶訊息能編輯。
		if (!IsAssistant) {
			Bar.Children.Add(MkFootBtn(Todo.I18n("編輯"), () => _Vm?.BeginEdit((VmChatUserItem)Item)));
		}
		Bar.Children.Add(MkFootBtn(Todo.I18n("刪除"), () => _Vm?.DeleteTurnOf(Item.TurnStartId)));
		if (IsAssistant) {
			Bar.Children.Add(MkFootBtn(Todo.I18n("重新生成"), () => _Vm?.Regenerate()));
		}
		// 右側時間: 與 DSH 一樣, 每條訊息都能看出是哪一刻。
		var Time = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(8, 0, 0, 0),
		};
		Time.Text(Item, x => x.MetaText);
		Bar.Children.Add(Time);
		// 預設低調，滑入該行才明顯：不搶正文的視線。
		Bar.Opacity = 0.35;
		Bar.PointerEntered += (_, _) => Bar.Opacity = 1;
		Bar.PointerExited += (_, _) => Bar.Opacity = 0.35;
		return Bar;
	}

	public partial Button MkFootBtn(str Label, Action OnClick) {
		var Btn = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(6, 2, 6, 2),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			Content = Label,
		};
		Btn.OnClick(_ => OnClick());
		return Btn;
	}

	public partial void CopyText(str Text) {
		var Top = TopLevel.GetTopLevel(this);
		if (Top?.Clipboard is null || str.IsNullOrEmpty(Text)) {
			return;
		}
		_ = Top.Clipboard.SetTextAsync(Text);
	}

	public partial void BeginEdit(str Text) {
		if (_InputBox is null) {
			return;
		}
		_InputBox.Text = Text;
		_InputBox.Focus();
		// 截斷重發要引擎的 Rewind; 還沒有時只把文字放回輸入框, 不假裝已經截斷。
		_Vm?.NotifyEditLoaded();
	}
}
