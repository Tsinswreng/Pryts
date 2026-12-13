namespace Pryts.Test.Agent.Mcp;

using Pryts.Biz.Agent.Mcp;
using Tsinswreng.CsCore;

[Doc("""
假的 MCP 宿主: 記下被呼叫幾次, 並可指定載入／關閉時拋出例外。

*為何要它*: 啟動流程的重點是「失敗不阻斷啟動」; 用假宿主才能製造載入失敗,
不必真的起一個壞掉的子進程。
""")]
public partial class FakeMcpHost : IMcpHost{
	[Doc("非空時 `LoadAsync` 直接拋出它。")]
	public Exception? LoadThrows {get;set;}

	[Doc("非空時 `DisposeAsync` 直接拋出它。")]
	public Exception? DisposeThrows {get;set;}

	[Doc("`LoadAsync` 被呼叫的次數。")]
	public i32 LoadCalls {get;set;}

	[Doc("`DisposeAsync` 被呼叫的次數。")]
	public i32 DisposeCalls {get;set;}

	[Doc("載入; 依 `LoadThrows` 決定是否拋出。")]
	public partial Task LoadAsync(CT Ct);

	[Doc("關閉; 依 `DisposeThrows` 決定是否拋出。")]
	public partial ValueTask DisposeAsync();
}
