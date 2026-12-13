namespace Pryts.Ui.Views.Chat;

using Avalonia;
using Pryts.Ui.Infra;
using Avalonia.Media;
using Tsinswreng.CsCore;

[Doc("""
對話區的樣式常量：字號、顏色、間距、尺寸都收在這一處。

*為何不直接用 AppTheme*: `AppTheme` 是全應用共用的（視窗底色、按鈕、輸入框）；
對話區有自己的語義（用戶氣泡、助手氣泡、工具卡片、錯誤），把它們塞進 `AppTheme`
會讓「主題」與「某一頁的版式」混在一起。共用色仍從 `AppTheme` 取，不重複宣告。

*為何全部是常量而不是樣式表*: 這些值在建立控件時直接讀，不需要 Avalonia 的 Style 選擇器；
用常量比 `Style` 少一層間接，也讓測試不必啟動 Avalonia 就能檢查。
真正需要「按類別批次設定」的（例如按鈕）仍走 `AppTheme` 的全域樣式。
""")]
public static partial class ChatStyles {

	[Doc("用戶氣泡底色：偏藍，與助手氣泡分得開。")]
	public static readonly IBrush BubbleUserBg = new SolidColorBrush(Color.Parse("#23405E"));

	[Doc("助手氣泡底色：與面板同色，靠左對齊。")]
	public static readonly IBrush BubbleAssistantBg = AppTheme.PanelBg;

	[Doc("工具卡片底色：比面板再深一階，讓卡片邊界看得出來。")]
	public static readonly IBrush ToolCardBg = new SolidColorBrush(Color.Parse("#15191E"));

	[Doc("工具卡片的邊框色。")]
	public static readonly IBrush ToolCardBorder = AppTheme.BorderColor;

	[Doc("錯誤氣泡底色。")]
	public static readonly IBrush ErrBg = new SolidColorBrush(Color.Parse("#3A1D1D"));

	[Doc("錯誤氣泡邊框色。")]
	public static readonly IBrush ErrBorder = new SolidColorBrush(Color.Parse("#7F2A2A"));

	[Doc("思考內容與次要提示的文字色。")]
	public static readonly IBrush ThinkingFg = new SolidColorBrush(Color.Parse("#9AA7B8"));

	[Doc("工具狀態「執行中」的顏色。")]
	public static readonly IBrush StateRunning = AppTheme.Accent;

	[Doc("工具狀態「成功」的顏色。")]
	public static readonly IBrush StateOk = new SolidColorBrush(Color.Parse("#4ADE80"));

	[Doc("工具狀態「失敗」的顏色。")]
	public static readonly IBrush StateFailed = new SolidColorBrush(Color.Parse("#F87171"));

	[Doc("等寬字族：工具參數與結果用它，縮排才對得齊。")]
	public static readonly FontFamily MonoFont = new("Cascadia Mono,Consolas,DejaVu Sans Mono,monospace");

	[Doc("氣泡內距。")]
	public static readonly Thickness BubblePadding = new(12, 8, 12, 8);

	[Doc("氣泡之間的垂直間距。")]
	public static readonly Thickness ItemMargin = new(12, 4, 12, 4);

	[Doc("工具卡片內距。")]
	public static readonly Thickness CardPadding = new(10);

	[Doc("氣泡最大寬度；太寬的一行字很難讀。")]
	public const f64 MaxBubbleWidth = 760;

	[Doc("工具卡片內參數／結果區塊的最大高度；超過時由內層 ScrollViewer 滾動。")]
	public const f64 MaxToolBoxHeight = 180;

	[Doc("輸入框最小高度（約三行）。")]
	public const f64 InputMinHeight = 64;

	[Doc("輸入框最大高度；再高就由輸入框自己的滾動區處理。")]
	public const f64 InputMaxHeight = 180;

	[Doc("多行輸入框的內距。")]
	public static readonly Thickness InputPadding = new(8, 6, 8, 6);

	[Doc("輸入區整體的內距。")]
	public static readonly Thickness InputAreaPadding = new(12, 8, 12, 10);

	[Doc("結果正文的截斷長度；超過就截斷並註明，全文不入控件樹。")]
	public const i32 ResultPreviewMaxChars = 8000;

	[Doc("工具參數的截斷長度。")]
	public const i32 ArgsPreviewMaxChars = 4000;
}
