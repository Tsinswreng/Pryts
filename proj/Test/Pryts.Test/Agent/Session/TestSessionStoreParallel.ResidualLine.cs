namespace Pryts.Test.Agent.Session;

using Tsinswreng.CsTreeTest;

// 聲明文件：殘行改寫用例的聲明；實現見 TestSessionStoreParallel.ResidualLine.Impl.cs。
public partial class TestSessionStoreParallel {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterResidualLine();

	[Doc("日誌帶殘行時, Read 截斷與 TruncateBefore 改寫的結果要一致(不再鎖死改寫)。")]
	public partial Task<nil> Store_ResidualLine_RewriteMatchesRead(obj? O);
}
