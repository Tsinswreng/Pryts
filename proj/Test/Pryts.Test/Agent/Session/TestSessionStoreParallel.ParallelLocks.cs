namespace Pryts.Test.Agent.Session;

using Tsinswreng.CsTreeTest;

// 聲明文件：分鎖與批量寫入的用例聲明；實現見 TestSessionStoreParallel.ParallelLocks.Impl.cs。
public partial class TestSessionStoreParallel {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterParallelLocks();

	[Doc("不同會話的寫入不該被彼此的鎖擋住（分鎖生效）。")]
	public partial Task<nil> Store_PerLocks_DifferentSessions_AppendConcurrently(obj? O);

	[Doc("同一會話的並發追加, 日誌行數要一一對應, 不許交錯或丟行。")]
	public partial Task<nil> Store_PerLocks_SameSession_NoInterleavedLines(obj? O);

	[Doc("同一 id 重複 Create 要被拒絕（存在性檢查在鎖內）。")]
	public partial Task<nil> Store_Create_DuplicateId_Rejected(obj? O);
}
