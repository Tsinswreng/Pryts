using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本文件只測工具卡片相關行為；聲明在本檔，實現在 TestChatTool.Impl.cs。
public partial class TestVmChat {
	public partial void RegisterChatTool();

	[Doc("工具調用先以「執行中」出現，結果回來後轉成「失敗」並帶上錯誤正文。")]
	public partial Task<nil> Chat_ToolCard_TransitionsToFailed(obj? O);

	[Doc("工具卡片可折疊：參數預設收起，切換後展開；結果預設展開。")]
	public partial Task<nil> Chat_ToolCard_TogglesArgsAndResult(obj? O);
}
