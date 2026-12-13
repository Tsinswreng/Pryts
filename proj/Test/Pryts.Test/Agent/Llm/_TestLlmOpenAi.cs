namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsTreeTest;

[Doc("""
`SvcLlmOpenAi` 的測試類主檔: 只取被測對象、串起各分片。

*一個被測函數一個分片*: 串流的正常映射、失敗分類、重試、請求組裝各佔一個檔案,
失敗時從用例名就能看出是哪一塊壞了。
""")]
public partial class TestLlmOpenAi : Tester{
	[Doc("""
	掛上各分片; 分片自己往本測試類的節點上掛用例。
	""")]
	public override void Init(){
		RegisterStream();
		RegisterErr();
		RegisterRetry();
		RegisterReqBody();
	}
}
