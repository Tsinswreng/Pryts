namespace Pryts.Test.Agent.Session;

using Tsinswreng.CsTreeTest;

[Doc("""
會話存儲的並行與韌性測試類（新建, 審查修復的配套）。

覆蓋四個修復點:
- 效-3: 按會話 id 分鎖後, 不同會話的寫入不再互相阻塞。
- 效-4: 批量追加入口一次開檔寫完整批。
- 功-6: 帶殘行的日誌「能回放也能改寫」。
- 功-9: 重複 Create(同 id)在鎖內被拒絕。

*為何用真存儲*: 這些行爲的關鍵在檔案鎖與磁碟上的日誌形狀, 記憶體假存儲測不到。
藉 `EngineTestKit.MkEnv` 拿現成的臨時目錄與存儲實例。
""")]
public partial class TestSessionStoreParallel : Tester {
	[Doc("掛上本類的用例。")]
	public override void Init() {
		TestNode.NonParallelizable = true;
		RegisterParallelLocks();
		RegisterAppendBatch();
		RegisterResidualLine();
	}
}
