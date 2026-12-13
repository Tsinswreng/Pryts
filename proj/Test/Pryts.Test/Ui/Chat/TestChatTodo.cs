using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本文件只測待辦區；聲明在本檔，實現在 TestChatTodo.Impl.cs。
public partial class TestVmChat {
	public partial void RegisterChatTodo();

	[Doc("待辦事件解析成清單，且後一條事件整份覆蓋前一條。")]
	public partial Task<nil> Chat_Todo_ParsesAndReplaces(obj? O);

	[Doc("待辦區可折疊；無法解析的 JSON 當作沒有待辦，不拋例外。")]
	public partial Task<nil> Chat_Todo_ToggleAndBadJson(obj? O);
}
