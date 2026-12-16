namespace Pryts.Ui.Infra;

using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Tsinswreng.CsCore;

[Doc("""
全應用的主題與樣式常量。

*為何集中在這裡*：字號、顏色、圓角、控件內距若散在各個 View 裡，
換一次深色主題就要逐個檔案找；集中之後「改一處、全域生效」。

*深色為預設*：本產品長期在終端機旁邊使用，淺色背景在夜間過亮。
主題變體由 {nameof(EnsureApplied)} 設成 {nameof(ThemeVariant.Dark)}。

*全域不用圓角*：設計規範要求；本類對常用控件統一設 `CornerRadius = 0`。
需要的話可以用圓形（例如頭像），但不用圓角矩形。

*按鈕撐滿父容器*：`Button` 的水平對齊與內容對齊都設為 Stretch，
相鄰按鈕之間不另加 Margin，點擊判定不會出現空隙。

*本類只碰 {nameof(Application)} 的全域樣式表*：不引用任何視圖，
故可被任何入口層呼叫，也不阻斷其他平臺。
""")]
public static partial class AppTheme {
	[Doc("主視窗背景色。")]
	public static readonly IBrush WindowBg = new SolidColorBrush(Color.Parse("#121417"));

	[Doc("面板／工具列背景色。")]
	public static readonly IBrush PanelBg = new SolidColorBrush(Color.Parse("#1B1F24"));

	[Doc("輸入框背景色。")]
	public static readonly IBrush InputBg = new SolidColorBrush(Color.Parse("#0E1114"));

	[Doc("分隔線與邊框色。")]
	public static readonly IBrush BorderColor = new SolidColorBrush(Color.Parse("#2C333B"));

	[Doc("主要文字色。")]
	public static readonly IBrush TextPrimary = new SolidColorBrush(Color.Parse("#E6E9ED"));

	[Doc("次要文字色（說明、狀態列）。")]
	[Doc("關閉鈕 hover 的底色；白字壓上去要看得清。")]
	public static readonly IBrush DangerBg = new SolidColorBrush(Color.Parse("#8B1E1E"));

	[Doc("次要文字：未選中頁籤、底部「更多」等；要比 TextMuted 亮, 不能與背景糊在一起。")]
	public static readonly IBrush TextSecondary = new SolidColorBrush(Color.Parse("#C3CBD6"));

	public static readonly IBrush TextMuted = new SolidColorBrush(Color.Parse("#98A2B3"));

	[Doc("強調色（主要按鈕、選中項）。")]
	public static readonly IBrush Accent = new SolidColorBrush(Color.Parse("#3B82F6"));

	[Doc("會話清單選中項的底色；比面板亮一階，選中要一眼看出來。")]
	public static readonly IBrush SelectedBg = new SolidColorBrush(Color.Parse("#2B3B52"));

	[Doc("會話清單 hover 的底色；比選中弱，但要有回饋。")]
	public static readonly IBrush HoverBg = new SolidColorBrush(Color.Parse("#1A2028"));

	[Doc("標題字號。")]
	public const f64 FontTitle = 20;

	[Doc("小標題字號。")]
	public const f64 FontSubTitle = 14;

	[Doc("正文字號。")]
	public const f64 FontNormal = 13;

	[Doc("輔助文字字號。")]
	public const f64 FontSmall = 11;

	[Doc("側邊欄寬度。")]
	public const f64 SidebarWidthPx = 300;

	[Doc("主區標題列高度；DSH 的 titleRow 是 30px。")]
	public const f64 HeaderHeight = 30;

	[Doc("主區表頭最小高度；含 10px 上內距、30px 標題列與 38px 頁籤帶。")]
	public const f64 HeaderMinHeight = 76;

	[Doc("頁籤帶高度。")]
	public const f64 TabHeight = 38;

	[Doc("狀態列高度。")]
	public const f64 StatusHeight = 28;

	[Doc("側邊欄底色。")]
	public static readonly IBrush SidebarBg = new SolidColorBrush(Color.Parse("#14171C"));

	[Doc("輸入卡片底色。")]
	public static readonly IBrush CardBg = new SolidColorBrush(Color.Parse("#171B21"));

	[Doc("狀態膠囊底色。")]
	public static readonly IBrush CapsuleBg = new SolidColorBrush(Color.Parse("#22272F"));

	[Doc("選中頁籤的指示條顏色。")]
	public static readonly IBrush TabIndicator = new SolidColorBrush(Color.Parse("#E6E9ED"));

	[Doc("較大字號，用於標題與圖標。")]
	public const f64 FontLarge = 16;


	[Doc("工具列與狀態列的統一高度。")]
	public const f64 BarHeight = 38;

	[Doc("一般控件的最小高度。")]
	public const f64 ControlHeight = 32;

	[Doc("左側會話清單的寬度。")]
	public const f64 SidebarWidth = 300;

	[Doc("側欄可拖動的最小寬度。")]
	public const f64 SidebarMinWidth = 220;

	[Doc("側欄可拖動的最大寬度。")]
	public const f64 SidebarMaxWidth = 480;

	[Doc("側欄與主區之間分隔條的寬度。")]
	public const f64 SidebarSplitterWidth = 4;

	[Doc("工作區組頭的高度。")]
	public const f64 SidebarGroupHeadHeight = 30;

	[Doc("工作區組頭內容的間距。")]
	public const f64 SidebarGroupSpacing = 4;

	[Doc("側欄圖標列的間距。")]
	public const f64 SidebarIconSpacing = 2;

	[Doc("標題列左側內容的間距。")]
	public const f64 HeaderLeftSpacing = 8;

	[Doc("展開側欄按鈕的內距。")]
	public static readonly Thickness ExpandButtonPadding = new(6, 2);

	[Doc("工作區組頭動作按鈕的尺寸。")]
	public const f64 SidebarGroupActionSize = 22;

	[Doc("工作區組頭動作按鈕的外距。")]
	public static readonly Thickness SidebarGroupActionMargin = new(0, 0, 4, 0);

	[Doc("圖標按鈕的尺寸。")]
	public const f64 IconButtonSize = 22;

	[Doc("圖標按鈕的內距。")]
	public static readonly Thickness IconButtonPadding = new(0);

	[Doc("圖標按鈕 hover 時的底色。")]
	public static readonly IBrush IconHoverBg = new SolidColorBrush(Color.Parse("#2A3038"));

	[Doc("工作區組頭 hover 時的底色。")]
	public static readonly IBrush GroupHoverBg = new SolidColorBrush(Color.Parse("#20252C"));

	[Doc("搜尋框外距。")]
	public static readonly Thickness SidebarSearchMargin = new(12, 2, 12, 6);

	[Doc("重命名面板內距。")]
	public static readonly Thickness SidebarRenamePadding = new(10);

	[Doc("重命名面板外距。")]
	public static readonly Thickness SidebarRenameMargin = new(8, 0, 8, 8);

	[Doc("重命名面板內容間距。")]
	public const f64 SidebarRenameSpacing = 6;

	[Doc("置頂圖標的外距。")]
	public static readonly Thickness SidebarPinMargin = new(2, 0, 4, 0);

	[Doc("搜尋無結果提示的外距。")]
	public static readonly Thickness SidebarEmptyMargin = new(12, 8);

	[Doc("標題列分段膠囊的高度。")]
	public const f64 HeaderCapsuleHeight = 26;

	[Doc("會話清單單列的固定高度。")]
	public const f64 SessionRowHeight = 56;

	[Doc("自繪標題欄高度（DIP）；同時交給視窗的 ExtendClientAreaTitleBarHeightHint。")]
	public const f64 TitleBarHeight = 36;

	[Doc("標題欄底色；比內容區深一階，讓它看起來是視窗的一層而不是內容的一部分。")]
	public static readonly IBrush TitleBarBg = new SolidColorBrush(Color.Parse("#0E1114"));

	[Doc("標題欄視窗按鈕的寬度；方形按鈕。")]
	public const f64 WindowButtonWidth = 46;

	[Doc("視窗按鈕 hover 底色（最小化／最大化）。")]
	public static readonly IBrush WindowBtnHoverBg = new SolidColorBrush(Color.Parse("#242A32"));

	[Doc("關閉鈕 hover 底色；紅底是桌面應用的通行語義。")]
	public static readonly IBrush WindowBtnCloseHoverBg = new SolidColorBrush(Color.Parse("#C42B1C"));

	[Doc("標題欄左側圖標槽的固定寬度；折疊側欄時放展開按鈕，展開時留白，兩者不互相遮蓋。")]
	public const f64 TitleBarIconSlot = 28;

	[Doc("頂欄模型下拉的最小寬度；要放得下完整模型名。")]
	public const f64 ModelComboMinWidth = 260;

	[Doc("模型上下文窗口的估算值；狀態列的上下文佔用百分比用它作分母。")]
	public const i64 ContextWindowTokens = 200_000;

	[Doc("狀態列與工具列的統一向內距。")]
	public static readonly Thickness BarPadding = new(16, 0);

	[Doc("主區標題列的左右內距。")]
	public static readonly Thickness HeaderMargin = new(0);

	[Doc("頁籤列的左內距；右側留空讓指示條自然結束。")]
	public static readonly Thickness TabsMargin = new(0);

	[Doc("底部狀態列的外距。")]
	public static readonly Thickness StatusBarMargin = new(16, 0, 16, 0);

	[Doc("狀態列左段的右內距。")]
	public static readonly Thickness StatusLeftMargin = new(0, 0, 12, 0);

	[Doc("狀態列右段的左內距。")]
	public static readonly Thickness StatusRightMargin = new(12, 0, 0, 0);

	[Doc("側欄 logo 列的外距。")]
	public static readonly Thickness SidebarLogoMargin = new(16, 12, 8, 8);

	[Doc("側欄新建按鈕的外距。")]
	public static readonly Thickness SidebarNewMargin = new(12, 4, 12, 10);

	[Doc("側欄導航列的外距。")]
	public static readonly Thickness SidebarNavMargin = new(8, 0, 8, 10);

	[Doc("工作區組頭的外距。")]
	public static readonly Thickness SidebarGroupHeadMargin = new(12, 4);

	[Doc("工作區「展開其餘」的外距；比組頭多縮一級。")]
	public static readonly Thickness SidebarGroupMoreMargin = new(24, 4);

	[Doc("主區表頭的外距；DSH 為 10px 28px 0 20px。")]
	public static readonly Thickness HeaderPadding = new(20, 10, 28, 0);

	[Doc("主區表頭底部的 0.5px 分隔線。")]
	public static readonly Thickness HeaderBorderThickness = new(0, 0, 0, 0.5);

	[Doc("標題列膠囊的內距。")]
	public static readonly Thickness CapsulePadding = new(8, 3);

	[Doc("標題列膠囊之間的間距。")]
	public const f64 CapsuleSpacing = 8;

	[Doc("狀態列上下文進度條的寬度。")]
	public const f64 ContextBarWidth = 64;

	[Doc("狀態列上下文進度條的高度。")]
	public const f64 ContextBarHeight = 4;

	[Doc("會話清單標題列的外距。")]
	public static readonly Thickness SidebarHeaderMargin = new(12, 10, 12, 6);

	[Doc("側欄新建按鈕的高度。")]
	public const f64 SidebarNewHeight = 34;

	[Doc("側欄新建按鈕的內距。")]
	public static readonly Thickness SidebarNewPadding = new(12, 0);

	[Doc("側欄導航列單列高度。")]
	public const f64 SidebarNavRowHeight = 30;

	[Doc("側欄導航列單列內距。")]
	public static readonly Thickness SidebarNavRowPadding = new(8, 0);

	[Doc("側欄「更多」按鈕高度。")]
	public const f64 SidebarMoreHeight = 32;

	[Doc("側欄「更多」按鈕內距。")]
	public static readonly Thickness SidebarMorePadding = new(16, 0);

	[Doc("工作區會話列高度。")]
	public const f64 SidebarSessionRowHeight = 32;

	[Doc("工作區會話標題的左內距。")]
	public static readonly Thickness SidebarSessionTitleMargin = new(24, 0, 6, 0);

	[Doc("工作區刪除按鈕的內距。")]
	public static readonly Thickness SidebarDeletePadding = new(8, 2);

	[Doc("狀態列中段的外距。")]
	public static readonly Thickness StatusCenterMargin = new(12, 0);

	[Doc("狀態列上下文段的間距。")]
	public const f64 StatusContextSpacing = 6;

	[Doc("配額對話框的內距。")]
	public static readonly Thickness QuotaDialogPadding = new(16);

	[Doc("配額對話框的欄距。")]
	public const f64 QuotaDialogSpacing = 10;

	[Doc("會話清單單列的外距；與固定列高一起決定行距。")]
	public static readonly Thickness SessionRowMargin = new(8, 4);

	[Doc("狀態列豎分隔線的外距。")]
	public static readonly Thickness StatusDividerMargin = new(8, 10);

	[Doc("是否已套用過；全域樣式只能加一次，重複加會讓同一條 Setter 生效多次。")]
	static bool _Applied;

	[Doc($$"""
	套用深色主題與全域樣式；可重複呼叫，只有第一次有效果。
	#Rtn[無]
	""")]
	public static partial void EnsureApplied();

	[Doc("建立「所有按鈕」的全域樣式。")]
	private static partial Style BuildButtonStyle();

	[Doc("建立「所有輸入類控件」的全域樣式（去圓角、深色底）。")]
	private static partial Style BuildInputStyle();

	[Doc("建立「下拉框」的全域樣式（去圓角、深色底）。")]
	private static partial Style BuildComboStyle();

	[Doc("建立「清單項」的全域樣式（去圓角、撐滿寬度）。")]
	private static partial Style BuildListItemStyle();

	[Doc("建立清單選中項的樣式；顏色集中在主題，不在各視圖重複。")]
	private static partial Style BuildListItemSelectedStyle();

	[Doc("建立清單 hover 項的樣式；顏色集中在主題，不在各視圖重複。")]
	private static partial Style BuildListItemHoverStyle();

	[Doc("建立選單外觀樣式；統一 0 圓角，不跟隨 Fluent 的圓角。")]
	private static partial Style BuildMenuStyle();
}
