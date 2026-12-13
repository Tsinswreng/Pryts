//Impl: 聲明見 SvcMcpHost.cs。
namespace Pryts.Biz.Agent.Mcp;

using Pryts.Core.Tools;

public partial class SvcMcpHost{
	public partial SvcMcpHost(IMcpCfgSrc CfgSrc, IToolRegistry Registry, OptMcp Opt){
		this.CfgSrc = CfgSrc;
		this.Registry = Registry;
		this.Opt = Opt;
	}

	public partial async Task LoadAsync(CT Ct){
		foreach(var Cfg in CfgSrc.Servers){
			// 1: 設定不全的項目直接跳過: 沒有名字就無法加前綴, 沒有命令就起不來。
			if(str.IsNullOrWhiteSpace(Cfg.Name) || str.IsNullOrWhiteSpace(Cfg.Command)){
				Warnings.Add("[config] MCP server entry is missing `Name` or `Command`; skipped.");
				continue;
			}

			// 2: 每個伺服器各自隔離: 一個起不來不影響其他。
			SvcMcpClient? Client = null;
			try{
				Client = await ConnectAsync(Cfg, Ct).ConfigureAwait(false);
				var Tools = await Client.ListToolsAsync(Ct).ConfigureAwait(false);

				foreach(var Info in Tools){
					var Tool = new McpTool(Cfg.Name, Info, Client);
					// 3: 重名時跳過並警告。加前綴之後正常不會撞, 撞了就是設定或伺服器有問題。
					if(Registry.Find(Tool.Def.Name) is not null){
						Warnings.Add($"[{Cfg.Name}] tool name `{Tool.Def.Name}` is already registered; skipped.");
						continue;
					}
					Registry.All.Add(Tool);
				}

				// 4: 沒有工具也要留著連線: 伺服器可能之後才註冊工具, 而呼叫端仍可能直接呼叫。
				Clients.Add(Client);
			} catch(Exception Ex){
				// 啟動或列工具失敗: 回收這一個, 記警告, 繼續下一個。
				if(Client is not null){
					await Client.DisposeAsync().ConfigureAwait(false);
				}
				Warnings.Add($"[{Cfg.Name}] {Ex.Message}");
			}
		}
	}

	public partial async ValueTask DisposeAsync(){
		// 逐個回收; 單一回收失敗不影響其餘。
		foreach(var Client in Clients){
			try{
				await Client.DisposeAsync().ConfigureAwait(false);
			} catch(Exception Ex) when (Ex is McpErr or InvalidOperationException or ObjectDisposedException){
				Warnings.Add($"[{Client.Cfg.Name}] failed to shut down: {Ex.Message}");
			}
		}
		Clients.Clear();
	}

	private partial async Task<SvcMcpClient> ConnectAsync(McpServerCfg Cfg, CT Ct){
		var Client = new SvcMcpClient(Cfg, Opt, null);
		try{
			await Client.StartAsync(Ct).ConfigureAwait(false);
			return Client;
		} catch(Exception Ex) when (Ex is not OperationCanceledException){
			// 起不來時把子進程收乾淨再往上拋; 否則每次重試都漏一個進程。
			// 取消不進這條路: 呼叫方要的是立刻結束, 由上層決定是否回收。
			await Client.DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}
}
