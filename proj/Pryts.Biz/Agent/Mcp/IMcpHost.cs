namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
MCP 宿主的生命週期面。

*為何抽介面*: 啟動流程只關心「載入」與「關閉」兩件事; 抽成介面之後,
測試可以用假宿主驗證「單個伺服器失敗不阻斷啟動」, 不必真的起子進程,
也不必讓 {{nameof(SvcMcpHost)}} 為了可測而改成虛方法。
""")]
public interface IMcpHost{
	[Doc("連上清單裡的全部伺服器並把工具掛進註冊表; 單個伺服器失敗只記警告。")]
	Task LoadAsync(CT Ct);

	[Doc("回收全部子進程; 重複呼叫無害。")]
	ValueTask DisposeAsync();
}
