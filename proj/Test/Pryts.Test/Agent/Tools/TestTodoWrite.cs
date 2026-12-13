namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測待辦清單工具，且只有聲明；實現見 `TestTodoWrite.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterTodoWrite();

	[Doc("要寫入一條 Todo 事件，內含完整 JSON 陣列與人類可讀摘要。")]
	public partial Task<nil> TodoWrite_WritesTodoEvent(obj? O);

	[Doc("空陣列要清空清單。")]
	public partial Task<nil> TodoWrite_EmptyClears(obj? O);

	[Doc("只讀模式仍要放行。")]
	public partial Task<nil> TodoWrite_ReadOnly_Allowed(obj? O);

	[Doc("沒有會話存儲時要回錯，不能崩。")]
	public partial Task<nil> TodoWrite_StoreMissing_Error(obj? O);

	[Doc("未知的 status 要回清楚的錯誤。")]
	public partial Task<nil> TodoWrite_BadStatus_Error(obj? O);
}
