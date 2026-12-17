namespace Pryts.Test.Agent.Session;

using Tsinswreng.CsTreeTest;

// 聲明文件：批量追加用例的聲明；實現見 TestSessionStoreParallel.AppendBatch.Impl.cs。
public partial class TestSessionStoreParallel {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterAppendBatch();

	[Doc("批量追加一次寫完整批, 事件順序與內容一一對應。")]
	public partial Task<nil> Store_AppendBatch_WritesAllInOrder(obj? O);

	[Doc("空批次不寫檔也不報錯。")]
	public partial Task<nil> Store_AppendBatch_Empty_NoOp(obj? O);
}
