//Impl: 聲明見 LocalClientBoot.cs。
namespace Pryts.Biz.LocalClient;

using Pryts.Biz.Agent.Mcp;
using Pryts.Core;

public static partial class LocalClientBoot{
	public static partial async Task<nil> Start(IMcpHost Host, CT Ct){
		try{
			await Host.LoadAsync(Ct).ConfigureAwait(false);
		}
		// 取消是呼叫方的意思, 原樣往上拋; 其餘失敗只記警告。
		catch(Exception Ex) when (Ex is not OperationCanceledException){
			AppLog.Warn($"MCP servers failed to load: {Ex.Message}");
		}
		return NIL;
	}

	public static partial async Task<nil> Stop(IMcpHost Host, CT Ct){
		try{
			await Host.DisposeAsync().ConfigureAwait(false);
		} catch(Exception Ex) when (Ex is not OperationCanceledException){
			AppLog.Warn($"MCP servers failed to shut down: {Ex.Message}");
		}
		return NIL;
	}
}
