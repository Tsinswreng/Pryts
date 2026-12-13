using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本文件只測輸入區相關的命令與純文字工具；聲明在本檔，實現在 TestChatControl.Impl.cs。
public partial class TestVmChat {
	public partial void RegisterChatControl();

	[Doc("停止：取消本輪、通知會話服務、狀態列改成已停止，且不再執行中。")]
	public partial Task<nil> Chat_Stop_CancelsTurnAndService(obj? O);

	[Doc("重新生成：分叉到最後一條用戶訊息之前，在新會話上重發，日誌不多重複輸入。")]
	public partial Task<nil> Chat_Regenerate_ForksBeforeLastUserMsg(obj? O);

	[Doc("附加圖片會更新旗標與說明，且只有圖片時也可以發送。")]
	public partial Task<nil> Chat_Images_UpdateFlags(obj? O);

	[Doc("截斷工具的邊界：短字串不動、長字串截斷、null 視為空。")]
	public partial Task<nil> Chat_Display_Truncate(obj? O);
}
