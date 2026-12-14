namespace Pryts.Ui.Views.Chat;

using System.IO;
using Avalonia;
using Avalonia.Controls;
using Pryts.Ui.Infra;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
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

	protected override partial obj Build(Vm Vm) {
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
		var Area = new StackGrid(IsRow: true);
		// 四列都要有定義：StackGrid 只負責「第幾個孩子放第幾列」，
		// 沒有 RowDefinitions 時四個孩子會全疊在同一個隱含列上。
		Area.RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto");
		Area.Classes.Add(Cls.InputArea);
		Area.Children(
			MkImageRow(Vm),
			MkEditor(Vm),
			MkButtonBar(Vm),
			MkStatusRow(Vm)
		);
		// StackGrid 是 Grid 的子類，沒有 Padding；要內距就包一層 Border，背景也順便由它提供。
		return new Border {
			Background = AppTheme.PanelBg,
			Padding = ChatStyles.InputAreaPadding,
			Child = Area,
		};
	}

	public partial Control MkImageRow(Vm Vm) {
		// 只有附加圖片時才佔高度；沒有圖片時整列收起，輸入區維持緊湊。
		var Row = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 8,
			Margin = new Thickness(0, 0, 0, 6),
		};
		Row.IsVisible(Vm, x => x.HasImages);

		var Note = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
		};
		Note.Text(Vm, x => x.ImageSummary);
		_TxtImages = Note;

		var Clear = new Button()
			.With(B => {
				_BtnClearImages = B;
				B.OnClick(_ => Vm.ClearImages());
			})
			.Content(Todo.I18n("清除圖片"));
		Clear.IsVisible(Vm, x => x.HasImages);

		Row.Children.Add(Note);
		Row.Children.Add(Clear);
		return Row;
	}

	public partial Control MkEditor(Vm Vm) {
		var Box = new TextBox {
			AcceptsReturn = true,
			TextWrapping = TextWrapping.Wrap,
			MinHeight = ChatStyles.InputMinHeight,
			MaxHeight = ChatStyles.InputMaxHeight,
			Padding = ChatStyles.InputPadding,
			Background = AppTheme.InputBg,
			Foreground = AppTheme.TextPrimary,
			// 多行輸入時從上方開始排，文字不會在中間跳。
			VerticalContentAlignment = VAlign.Top,
			PlaceholderText = Todo.I18n("輸入訊息；Enter 發送、Shift+Enter 換行"),
		};
		_InputBox = Box;
		Box.Text(Vm, x => x.InputText, BindingMode.TwoWay);
		Box.OnKeyDown(OnInputKeyDown);
		return Box;
	}

	public partial Control MkButtonBar(Vm Vm) {
		// 四顆等寬：每個按鈕都撐滿自己的欄，欄與欄之間沒有 Margin，點擊判定不會出現空隙。
		var Bar = new Grid {
			MinHeight = AppTheme.BarHeight,
			Margin = new Thickness(0, 8, 0, 0),
		};
		Bar.Classes.Add(Cls.InputBar);
		for (var i = 0; i < 4; i++) {
			Bar.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		}

		var Attach = new Button()
			.With(B => {
				_BtnAttach = B;
				B.OnClick(_ => PickImages());
			})
			.Content(Todo.I18n("附圖"));

		var Send = new Button()
			.With(B => {
				_BtnSend = B;
				B.OnClick(_ => Vm.Send());
			})
			.Content(Todo.I18n("發送"));
		Send.IsEnabled(Vm, x => x.CanSend);

		var StopBtn = new Button()
			.With(B => {
				_BtnStop = B;
				B.OnClick(_ => Vm.Stop());
			})
			.Content(Todo.I18n("停止"));
		StopBtn.IsEnabled(Vm, x => x.CanStop);

		var Regen = new Button()
			.With(B => {
				_BtnRegenerate = B;
				B.OnClick(_ => Vm.Regenerate());
			})
			.Content(Todo.I18n("重新生成"));
		Regen.IsEnabled(Vm, x => x.CanRegenerate);

		Grid.SetColumn(Attach, 0);
		Grid.SetColumn(Send, 1);
		Grid.SetColumn(StopBtn, 2);
		Grid.SetColumn(Regen, 3);
		Bar.Children.Add(Attach);
		Bar.Children.Add(Send);
		Bar.Children.Add(StopBtn);
		Bar.Children.Add(Regen);
		return Bar;
	}

	public partial Control MkStatusRow(Vm Vm) {
		var Row = new Grid {
			Margin = new Thickness(0, 6, 0, 0),
		};
		Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		Row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

		var Status = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
		};
		Status.Text(Vm, x => x.StatusText);
		_TxtStatus = Status;

		var Usage = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = AppTheme.TextMuted,
			VerticalAlignment = VAlign.Center,
			Margin = new Thickness(12, 0, 0, 0),
		};
		Usage.Text(Vm, x => x.UsageText);
		Usage.IsVisible(Vm, x => x.HasUsage);
		_TxtUsage = Usage;

		Grid.SetColumn(Status, 0);
		Grid.SetColumn(Usage, 1);
		Row.Children.Add(Status);
		Row.Children.Add(Usage);
		return Row;
	}

	public partial Control MkItem(VmChatItem Item) {
		// 每項自帶上下間距；外層不再加 Margin，虛擬化時才不會出現雙倍間距。
		Control Inner = Item switch {
			VmChatUserItem User => MkUserBubble(User),
			VmChatAssistantItem Assistant => MkAssistantBubble(Assistant),
			VmChatToolItem Tool => MkToolCard(Tool),
			VmChatErrItem Err => MkErrBox(Err),
			VmChatInfoItem Info => MkInfoLine(Info),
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
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1 - ChatStyles.BubbleWidthRatio, GridUnitType.Star)));
			Grid.SetColumn(Inner, 0);
			Inner.HorizontalAlignment = HAlign.Left;
		}
		Row.Children.Add(Inner);

		// 清單項在虛擬化面板裡可能被以無限寬度量測；不把寬度釘住，
		// 85% 欄位就等於「內容有多寬就多寬」，長字串會直接頂出視窗。
		// 這裡把列寬綁到清單視窗寬（扣掉左右間距），氣泡才有真正的上限。
		if (_ListTranscript is not null) {
			Row.Bind(
				Layoutable.WidthProperty,
				new Binding(nameof(_ListTranscript.Bounds.Width)) {
					Source = _ListTranscript,
					Converter = new FuncValueConverter<double, double>(
						W => Math.Max(160, W - ChatStyles.ItemMargin.Left - ChatStyles.ItemMargin.Right)
					),
				}
			);
		}

		return new Border {
			Margin = ChatStyles.ItemMargin,
			Child = Row,
		};
	}

	public partial Control MkUserBubble(VmChatUserItem Item) {
		var Stack = new StackPanel { Spacing = 4 };

		var Text = new TextBlock {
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

		Stack.Children.Add(Text);
		Stack.Children.Add(Note);
		return new Border {
			Background = ChatStyles.BubbleUserBg,
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.BubblePadding,
			HorizontalAlignment = HAlign.Stretch,
			Child = Stack,
		};
	}

	public partial Control MkAssistantBubble(VmChatAssistantItem Item) {
		var Stack = new StackPanel { Spacing = 6 };
		Stack.Children.Add(MkThinking(Item));

		var Text = new TextBlock {
			TextWrapping = TextWrapping.Wrap,
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.TextPrimary,
		};
		Text.Text(Item, x => x.WrappedText);

		// 串流游標：只有串流中才出現，提示「還在長」。
		var Mark = new TextBlock {
			Text = "▍",
			FontSize = AppTheme.FontNormal,
			Foreground = AppTheme.Accent,
		};
		Mark.IsVisible(Item, x => x.IsStreaming);

		Stack.Children.Add(Text);
		Stack.Children.Add(Mark);
		return new Border {
			Background = ChatStyles.BubbleAssistantBg,
			BorderBrush = ChatStyles.BubbleAssistantBorder,
			BorderThickness = new Thickness(1),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.BubblePadding,
			HorizontalAlignment = HAlign.Stretch,
			Child = Stack,
		};
	}

	public partial Control MkThinking(VmChatAssistantItem Item) {
		// 1: 標題列：一行小字，點一下就展開／收起。默認收起，
		//    否則整段 reasoning 會把對話淹掉。
		var HeaderText = new TextBlock {
			FontSize = AppTheme.FontSmall,
			Foreground = ChatStyles.ThinkingHeaderFg,
			TextWrapping = TextWrapping.Wrap,
		};
		HeaderText.Text(Item, x => x.ThinkingHeader);

		var Header = new Button {
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(0),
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
		var Stack = new StackPanel { Spacing = 6 };

		// 1: 標頭：狀態色塊＋工具名置左，狀態文字／耗時／「參數」切換鈕置右。
		var Head = new Grid {
			ColumnSpacing = 8,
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
			FontSize = AppTheme.FontSubTitle,
			Foreground = AppTheme.TextPrimary,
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

		// 兩顆切換鈕排在同一行、等寬，貼齊卡片右緣；不要一顆在標頭、一顆在結果區，
		// 那會被看成兩塊互不相干的控件。
		var Toggle = new StackPanel {
			Orientation = Orientation.Horizontal,
			Spacing = 0,
			VerticalAlignment = VAlign.Center,
		};
		var ArgsBtn = new Button()
			.With(B => {
				B.OnClick(_ => Item.ToggleArgs());
				B.FontSize = AppTheme.FontSmall;
				B.Padding = new Thickness(10, 2, 10, 2);
				B.MinWidth = 56;
			})
			.Content(Todo.I18n("參數"));
		var ResultBtn = new Button()
			.With(B => {
				B.OnClick(_ => Item.ToggleResult());
				B.FontSize = AppTheme.FontSmall;
				B.Padding = new Thickness(10, 2, 10, 2);
				B.MinWidth = 56;
			})
			.Content(Todo.I18n("結果"));
		Toggle.Children.Add(ArgsBtn);
		Toggle.Children.Add(ResultBtn);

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
		ArgsScroll.IsVisible(Item, x => x.ArgsExpanded);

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

		var ResultText = new TextBlock {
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
		ResultScroll.IsVisible(Item, x => x.ShowResult);

		Stack.Children.Add(Head);
		Stack.Children.Add(ArgsScroll);
		Stack.Children.Add(ResultHead);
		Stack.Children.Add(ResultScroll);

		return new Border {
			Background = ChatStyles.ToolCardBg,
			BorderBrush = ChatStyles.ToolCardBorder,
			BorderThickness = new Thickness(1),
			CornerRadius = ChatStyles.ZeroRadius,
			Padding = ChatStyles.CardPadding,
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
}
