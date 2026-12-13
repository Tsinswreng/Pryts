//Impl: 聲明見 FakeMcpHost.cs。
namespace Pryts.Test.Agent.Mcp;

public partial class FakeMcpHost{
	public partial Task LoadAsync(CT Ct){
		LoadCalls++;
		if(LoadThrows is not null){
			throw LoadThrows;
		}
		return Task.CompletedTask;
	}

	public partial ValueTask DisposeAsync(){
		DisposeCalls++;
		if(DisposeThrows is not null){
			return ValueTask.FromException(DisposeThrows);
		}
		return ValueTask.CompletedTask;
	}
}
