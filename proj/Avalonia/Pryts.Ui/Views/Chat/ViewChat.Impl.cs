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
		// 用 StackGrid 自動給子項落列號。原生 Grid 的 .Cols(...) 只設列定義,
		// 不會替子項寫 Grid.Column, 子項會全擠在第 0 列而疊字。
		var Header = new StackGrid(IsRow: false).Cols("*,Auto");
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
		Header.Children(Title, Toggle);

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
		Stack.Children(Header, Scroll);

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

		// 點工具列／思考列的展開按鈕時，按鈕會取得焦點：
		// 1. ScrollViewer 預設會把取得焦點的控件 BringIntoView；
		// 2. ListBox 預設會把選中項自動滾到可見位置。
		// 兩者都會讓剛點的那一列跳走，使用者得追著滑鼠才能收起。全部關掉，
		// 位置就留在指標下面，原位再點一次即可收起。
		List.AutoScrollToSelectedItem = false;
		ScrollViewer.SetBringIntoViewOnFocusChange(List, false);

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
		};

		var Box = new TextBox {
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			MinHeight = 36,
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
		// 模型下拉與「未配置模型」提示互斥, 包在同一個格子裡 (StackGrid 自動落號一格一控件)。
		var Bottom = new StackGrid(IsRow: false) {
			// 依 ui-design 不再留中間空白：按鈕列直接貼住輸入框下緣，點擊判定也無縫。
			Margin = new Thickness(0),
			ColumnSpacing = 0,
		}.Cols("Auto,Auto,*,Auto,Auto,Auto");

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
		ToolTip.SetTip(Attach, Todo.I18n("附加圖片"));

		var Perm = new Button {
			Background = Brushes.Transparent,
			Foreground = AppTheme.TextMuted,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Height = 28,
			Padding = new Thickness(10, 0),
		};
		Perm.Content(new TextBlock().Text(Vm, x => x.PermDisplay));
		var PermMenu = new MenuFlyout();
		// MenuFlyout 不是 Panel，其 Items 是附加集合；Avalonia 的鏈式 Items() 只支援 ItemsControl，
		// 故此處用集合 API（不在「禁止 Children.Add」的範圍——那條針對佈局容器的子項挂載）。
		var FullItem = new MenuItem { Header = Todo.I18n("完全權限") };
		FullItem.OnClick(_ => Vm.RunPerm("full"));
		var RoItem = new MenuItem { Header = Todo.I18n("只讀模式") };
		RoItem.OnClick(_ => Vm.RunPerm("readonly"));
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

		// 模型槽: 下拉與「未配置」提示互斥。臨近控件之間不留點擊判定上的縫隙
		// (ui-design: 視覺間隔用控件自身 Padding 表達, 不用外距撐開)。
		var ModelSlot = new Panel();

		var ModelCombo = new ComboBox {
			MinWidth = 170,
			MaxWidth = 260,
			Height = 28,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(8, 0),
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
		ToolTip.SetTip(ModelCombo, Todo.I18n("在設定頁配置供應商與模型清單"));
		ModelCombo.IsVisible(Vm, x => x.HasModels);

		var NoModel = new TextBlock {
			Text = Todo.I18n("未配置模型"),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		NoModel.IsVisible(Vm, x => !x.HasModels);
		ToolTip.SetTip(NoModel, Todo.I18n("在設定頁配置供應商與模型清單"));
		ModelSlot.Children(ModelCombo, NoModel);

		// 送出是主動作: 主色按鈕由全域 Primary 樣式上色, hover/pressed 也由樣式統一。
		var Send = new Button {
			Content = "↑",
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Width = 32,
			Height = 28,
			Padding = new Thickness(0),
			HorizontalContentAlignment = HAlign.Center,
		};
		Send.Classes.Add(AppTheme.Cls.Primary);
		_BtnSend = Send;
		Send.OnClick(_ => Vm.Send());
		Send.IsEnabled(Vm, x => x.CanSend);
		ToolTip.SetTip(Send, Todo.I18n("發送訊息"));

		var Stop = new Button {
			Content = Todo.I18n("停止"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			CornerRadius = ChatStyles.ZeroRadius,
			BorderThickness = new Thickness(0),
			Height = 28,
			Padding = new Thickness(10, 0),
		};
		_BtnStop = Stop;
		Stop.OnClick(_ => Vm.Stop());
		Stop.IsVisible(Vm, x => x.CanStop);

		Bottom.Children(Attach, Perm, Metrics, ModelSlot, Send, Stop);

		var Hint = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(4, 2, 4, 0),
		};
		Hint.Text(Vm, x => x.InputHint);
		Hint.IsVisible(Vm, x => x.HasInputHint);
		var Cont = new StackGrid(IsRow: true).Rows("Auto,Auto,Auto");
		Cont.Children(Hint, Box, Bottom);
		Card.Children(Cont);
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

		// 只有用戶氣泡用「72%／28%」兩欄靠右並限制寬度；助手、工具、錯誤與系統提示
		// 都撐滿整列。助手思考列若也吃 72% 欄位，右邊 28% 會整條空着，思考預覽也會
		// 被提早省略；dsh 的 reasoning 行是用滿整個內容寬度的。
		var Row = new Grid();
		if (Item is VmChatUserItem) {
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1 - ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Grid.SetColumn(Inner, 1);
			// 撐滿泡泡欄位：短訊息也與長訊息同寬，左右陣營才對稱。
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		else if (Item is VmChatInfoItem) {
			// 系統提示是整列的一行灰字，不當成對話氣泡。
		}
		else {
			// 助手、工具、錯誤行都整列撐滿，右緣與對話區內距對齊。
			Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
			Inner.HorizontalAlignment = HAlign.Stretch;
		}
		Row.Children(Inner);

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
		// 同 MkTodoPanel：這個列佈局靠 StackGrid 自動落列號，否則標題與箭頭會疊在一起。
		var Row = new StackGrid(IsRow: false) {
			MinHeight = 24,
		}.Cols("*,Auto");
		Row.Children(Label, Arrow);
		var Btn = new Button {
			Content = Row,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0, 0, 0, 0.5),
			BorderBrush = ChatStyles.ToolCardBorder,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(0),
			MinHeight = 24,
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
		Display.Children(Text, Note, MkMsgFooter(Item.Text, false, Item));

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
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Height = 26,
			Padding = new Thickness(10, 0),
		};
		Save.Classes.Add(AppTheme.Cls.Primary);
		Save.OnClick(_ => _Vm?.CommitEdit(Item));
		var Cancel = new Button {
			Content = Todo.I18n("取消"),
			Background = AppTheme.CapsuleBg,
			Foreground = AppTheme.TextPrimary,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Height = 26,
			Padding = new Thickness(10, 0),
		};
		Cancel.OnClick(_ => _Vm?.CancelEdit(Item));
		var EditBar = new StackPanel { Orientation = Orientation.Horizontal };
		EditBar.Children(Save, Cancel);
		EditBar.IsVisible(Item, x => x.IsEditing);

		Stack.Children(Display, Editor, EditBar);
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
		Stack.Children(MkThinking(Item));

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

		Stack.Children(Text, Mark, MkMsgFooter(Item.Text, true, Item));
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
			VerticalAlignment = VAlign.Center,
		};
		HeaderText.Text(Item, x => x.ThinkingHeader);
		var Chevron = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = ChatStyles.ThinkingHeaderFg,
			VerticalAlignment = VAlign.Center,
		};
		Chevron.Text(Item, x => x.ThinkingChevron);
		// 摘要佔滿左欄，箭頭固定在列尾；文字不再手動截斷，空間用多少看實際寬度。
		var HeaderRow = new StackGrid(IsRow: false) { ColumnSpacing = 6 }.Cols("*,Auto");
		HeaderRow.Children(HeaderText, Chevron);

		var Header = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0),
			MinHeight = 24,
			MaxHeight = 24,
			// 撐滿氣泡寬：標題只是一行字，但整列都可點，視覺上也不會縮成一個小方塊。
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Stretch,
			Cursor = new Cursor(StandardCursorType.Hand),
			Content = HeaderRow,
		};
		Header.OnClick(_ => Item.ToggleThinking());

		// 1.5: 最左側是操作按鈕；複製、刪除、重新生成與用量時間都收進飛出選單，
		//      不再每條思考下面另佔一整列。兩個按鈕直接相接，中間不放 ColumnSpacing，
		//      否則那條縫就是點了沒反應的判斷死區。
		var HeaderLine = new StackGrid(IsRow: false) { ColumnSpacing = 0 }.Cols("Auto,*");
		HeaderLine.Children(MkAssistantActionButton(Item), Header);
		HeaderLine.IsVisible(Item, x => x.HasThinking);

		// 2: 正文：與正文同字號、次要文字色、不用斜體；只有展開時才在樹上佔位。
		var Body = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = ChatStyles.ThinkingFg,
			Margin = new Thickness(0, 2, 0, 2),
		};
		Body.Text(Item, x => x.Thinking);
		Body.IsVisible(Item, x => x.ShowThinkingBody);

		var Stack = new StackPanel { Spacing = 2 };
		Stack.Children(HeaderLine, Body);
		return Stack;
	}

	private partial Control MkAssistantActionButton(VmChatAssistantItem Item) {
		var Glyph = new TextBlock {
			Text = "⋯",
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			HorizontalAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};

		// 原本顯示在每條助手訊息底部的操作列，這裡收進這個按鈕的飛出選單。
		var Menu = new MenuFlyout();
		if (Item.HasThinking) {
			var CopyThinking = new MenuItem { Header = Todo.I18n("複製思考") };
			CopyThinking.OnClick(_ => CopyText(Item.Thinking));
			Menu.Items.Add(CopyThinking);
		}
		if (Item.HasBody) {
			var CopyReply = new MenuItem { Header = Todo.I18n("複製回覆") };
			CopyReply.OnClick(_ => CopyText(Item.Text));
			Menu.Items.Add(CopyReply);
		}
		var Del = new MenuItem { Header = Todo.I18n("刪除") };
		Del.OnClick(_ => _Vm?.DeleteTurnOf(Item.TurnStartId));
		Menu.Items.Add(Del);
		var Regen = new MenuItem { Header = Todo.I18n("重新生成") };
		Regen.OnClick(_ => _Vm?.Regenerate());
		Menu.Items.Add(Regen);
		if (!str.IsNullOrWhiteSpace(Item.MetaText)) {
			Menu.Items.Add(new Separator());
			Menu.Items.Add(new MenuItem { Header = Item.MetaText, IsEnabled = false });
		}

		var Btn = new Button {
			Content = Glyph,
			Flyout = Menu,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			CornerRadius = ChatStyles.ZeroRadius,
			Width = 22,
			Height = 24,
			MinHeight = 24,
			Padding = new Thickness(0),
			HorizontalAlignment = HAlign.Left,
			HorizontalContentAlignment = HAlign.Center,
			VerticalAlignment = VAlign.Center,
		};
		ToolTip.SetTip(Btn, Todo.I18n("訊息操作"));
		Btn.PointerEntered += (_, _) => {
			Btn.Background = AppTheme.IconHoverBg;
			Glyph.Foreground = AppTheme.Accent;
		};
		Btn.PointerExited += (_, _) => {
			Btn.Background = Brushes.Transparent;
			Glyph.Foreground = AppTheme.TextMuted;
		};
		return Btn;
	}

	public partial Control MkToolCard(VmChatToolItem Item) {
		var Stack = new StackPanel { Spacing = 4 };

		// 1: 標頭內容：狀態色塊＋動作標題＋摘要＋狀態＋耗時＋箭頭，排成一行。
		// 照 dsh 的過程行: 24 高、無卡片底、只有一條 0.5px 下邊線；摘要撐滿剩餘寬度。
		// 用 StackGrid 依加入順序自動落列。原生 Grid 的 .Cols(...) 只設列定義,
		// 不替子項寫 Grid.Column, 狀態色塊、標題、摘要、狀態、耗時、箭頭會全擠在第 0 列而疊字。
		var HeadContent = new StackGrid(IsRow: false) {
			ColumnSpacing = 8,
			MinHeight = 24,
		}.Cols("Auto,Auto,*,Auto,Auto,Auto");
		HeadContent.Children(
			MkToolDot(Item),
			MkToolName(Item),
			MkToolSummary(Item),
			MkToolState(Item),
			MkToolElapsed(Item),
			MkToolChevron(Item)
		);

		// 2: 標頭本身就是折疊開關：整行可點（dsh DisclosureRow 的 expandOnRowClick），
		//    箭頭只是指示器、不是唯一點擊區；運行中不可收起（沒有內容可收）。
		var Head = new Button {
			Content = HeadContent,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0, 0, 0, 0.5),
			BorderBrush = ChatStyles.ToolCardBorder,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = new Thickness(0),
			MinHeight = 24,
			HorizontalAlignment = HAlign.Stretch,
			HorizontalContentAlignment = HAlign.Stretch,
			Cursor = new Cursor(StandardCursorType.Hand),
		};
		Head.OnClick(_ => Item.ToggleCard());
		// 運行中尚無結果可看，整行仍可點但先不給「已展開」的視覺；到達結果後第一次點擊展開。
		Head.IsEnabled(Item, x => x.HasResult);

		// 3: 展開體：參數與結果。只有展開時才掛在樹上（dsh 的 `{open && children}`）。
		var Body = new StackPanel { Spacing = 4 };
		Body.IsVisible(Item, x => x.ShowBody);
		Body.Children(MkToolArgsBox(Item), MkToolResultBox(Item));
		Stack.Children(Head, Body);

		return new Border {
			Background = Brushes.Transparent,
			Padding = new Thickness(0, 0, 0, 2),
			HorizontalAlignment = HAlign.Stretch,
			Child = Stack,
		};
	}

	private partial Control MkToolDot(VmChatToolItem Item) {
		var Dot = new Border {
			Width = 8,
			Height = 8,
			CornerRadius = ChatStyles.ZeroRadius,
			VerticalAlignment = VAlign.Center,
		};
		Dot.Background(Item, x => x.StateBrush);
		return Dot;
	}

	private partial Control MkToolName(VmChatToolItem Item) {
		var Name = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextSecondary,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			TextWrapping = TextWrapping.NoWrap,
		};
		Name.Text(Item, x => x.Title);
		return Name;
	}

	private partial Control MkToolSummary(VmChatToolItem Item) {
		// 摘要佔 star 欄：長 description 或命令由 TextBlock 按實際寬度省略，不用再手動截短。
		var Summary = new TextBlock {
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			TextWrapping = TextWrapping.NoWrap,
		};
		Summary.Text(Item, x => x.Summary);
		return Summary;
	}

	private partial Control MkToolState(VmChatToolItem Item) {
		var State = new TextBlock {
			FontSize = AppTheme.FontSmall,
			VerticalAlignment = VAlign.Center,
		};
		State.Text(Item, x => x.StateText);
		State.Foreground(Item, x => x.StateBrush);
		return State;
	}

	private partial Control MkToolElapsed(VmChatToolItem Item) {
		var Elapsed = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Elapsed.Text(Item, x => x.ElapsedText);
		Elapsed.IsVisible(Item, x => x.HasElapsed);
		return Elapsed;
	}

	[Doc("""
	右側的折疊指示箭頭。
	*純指示器*: 點擊區是整行（dsh DisclosureRow 的 expandOnRowClick），
	箭頭只告訴使用者「點了會展開還是收起」，不是唯一可點的地方。
	運行中還沒有結果可看，箭頭藏起來以免誤導。
	""")]
	private partial Control MkToolChevron(VmChatToolItem Item) {
		var Chevron = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Chevron.Text(Item, x => x.HeaderGlyph);
		Chevron.IsVisible(Item, x => x.HasResult);
		return Chevron;
	}

	private partial Control MkToolArgsBox(VmChatToolItem Item) {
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
		return ArgsScroll;
	}

	private partial Control MkToolResultBox(VmChatToolItem Item) {
		var ResultTitle = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		ResultTitle.Text(Item, x => x.ResultHeader);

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
		var Box = new StackPanel { Spacing = 4 };
		Box.Children(ResultTitle, ResultScroll);
		return Box;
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
	*為何按鈕常駐*: hover 才出現需要額外的樣式與命中測試;
	文字用次要文字色維持層級，但不再靠低透明度淡出；滑入時轉強調色。
	""")]
	public partial Control MkMsgFooter(str Text, bool IsAssistant, VmChatItem Item) {
		var Bar = new StackPanel {
			Orientation = Orientation.Horizontal,
			// 相鄰按鈕不留點擊判定上的縫隙；視覺間隔由按鈕自己的 Padding 提供。
			Spacing = 0,
			Margin = new Thickness(0, 6, 0, 0),
		};
		// 編輯模式中整條操作列收起；助手的純思考步驟也收起，不再每步白佔一列。
		Bar.IsVisible(Item, x => x.ShowActions);
		Bar.Children(MkFootBtn(Todo.I18n("複製"), () => CopyText(Text)));
		// 助手沒有「編輯」：它走截斷重發，語義不同；只有用戶訊息能編輯。
		if (!IsAssistant) {
			Bar.Children(MkFootBtn(Todo.I18n("編輯"), () => _Vm?.BeginEdit((VmChatUserItem)Item)));
		}
		Bar.Children(MkFootBtn(Todo.I18n("刪除"), () => _Vm?.DeleteTurnOf(Item.TurnStartId)));
		if (IsAssistant) {
			Bar.Children(MkFootBtn(Todo.I18n("重新生成"), () => _Vm?.Regenerate()));
		}
		// 右側時間: 與 DSH 一樣, 每條訊息都能看出是哪一刻。
		var Time = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(8, 0, 0, 0),
		};
		Time.Text(Item, x => x.MetaText);
		Bar.Children(Time);
		// 操作列恆常可讀，不再用低透明度淡出；滑入時只把按鈕文字提亮，避免整條訊息看起來殘廢。
		return Bar;
	}

	public partial Button MkFootBtn(str Label, Action OnClick) {
		var Btn = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(6, 2, 6, 2),
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextSecondary,
			Content = Label,
		};
		Btn.OnClick(_ => OnClick());
		Btn.PointerEntered += (_, _) => Btn.Foreground = AppTheme.Accent;
		Btn.PointerExited += (_, _) => Btn.Foreground = AppTheme.TextSecondary;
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
