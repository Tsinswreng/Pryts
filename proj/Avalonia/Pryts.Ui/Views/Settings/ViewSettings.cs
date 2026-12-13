namespace Pryts.Ui.Views.Settings;

using Avalonia.Controls;
using Avalonia.Markup.Declarative;
using Pryts.Ui.Infra;
using Tsinswreng.Avln.Grid;
using Tsinswreng.CsCore;

[Doc("""
設定視圖：模型、API 金鑰、工作目錄、權限模式。

*版面*：標題列（Auto）、可滾動的表單（*）、底部按鈕列（Auto）。
表單外再包一層 `ScrollViewer`：視窗變矮時內容仍可捲動，不會被截掉。

*哪個控件對應哪個設定*：欄位順序即使用者心智模型；每個欄位都只有一行標籤加一個輸入控件。
""")]
public partial class ViewSettings : AppViewBase<VmSettings> {
	[Doc("唯一的無參構造器。")]
	public partial ViewSettings();

	[Doc("根容器：標題／表單／按鈕列。")]
	public StackGrid Root = new(IsRow: true);

	[Doc("模型名輸入框。")]
	public TextBox? _TxtModel;

	[Doc("API 金鑰輸入框；以密碼字元顯示。")]
	public TextBox? _TxtApiKey;

	[Doc("工作目錄輸入框。")]
	public TextBox? _TxtCwd;

	[Doc("只讀權限模式勾選框。")]
	public CheckBox? _ChkReadOnly;

	[Doc("MCP 伺服器名稱清單（只讀）。")]
	public TextBlock? _TxtMcpServers;

	[Doc("底部狀態文字。")]
	public TextBlock? _TxtStatus;

	[Doc("建立控件樹。")]
	protected override partial obj Build(VmSettings Vm);

	[Doc("生命週期回調：控件樹建好後從配置載入當前值。")]
	protected override partial void OnAfterInitialized();

	[Doc("建立一列「標籤 ＋ 輸入控件」。")]
	private static partial Control Field(str Label, Control Input);

	[Doc("關閉本設定視窗。")]
	public partial void CloseWindow();
}
