//Impl: 聲明見 TestMcpHost.cs。
namespace Pryts.Test.Agent.Mcp;

using System.Diagnostics;
using Pryts.Biz.Agent.Mcp;
using Pryts.Biz.Agent.Tools;
using Tsinswreng.CsTreeTest;

public partial class TestMcpTools{
	public partial void RegisterHost(){
		this.AddTestCase(nameof(Host_LoadsToolsIntoRegistry_IsolatesFailures), Host_LoadsToolsIntoRegistry_IsolatesFailures!);
		this.AddTestCase(nameof(Host_Dispose_KillsAllChildren), Host_Dispose_KillsAllChildren!);
	}

	public partial async Task<nil> Host_LoadsToolsIntoRegistry_IsolatesFailures(obj? O){
		var T = Assert.IsTrue;
		await using var Good = new FakeMcpServer("good");
		var CfgSrc = new FakeMcpCfgSrc();
		CfgSrc.Servers.Add(Good.Cfg);
		CfgSrc.Servers.Add(new McpServerCfg{
			Name = "bad",
			Command = System.IO.Path.Combine(
				System.IO.Path.GetTempPath()
				,"definitely-not-a-command-" + Guid.NewGuid().ToString("N")
			),
		});

		var Registry = new SvcToolRegistry([]);
		await using var Host = new SvcMcpHost(CfgSrc, Registry, new OptMcp{ RequestTimeout = TimeSpan.FromSeconds(10) });

		await Host.LoadAsync(default);

		T(Registry.All.Count == 2, $"好伺服器的兩個工具都應掛上，實際 {Registry.All.Count}");
		T(Registry.Find("mcp__good__echo") is not null, "echo 應以 `mcp__good__echo` 掛上");
		T(Registry.Find("mcp__good__fail") is not null, "fail 應以 `mcp__good__fail` 掛上");
		T(Host.Warnings.Count == 1, $"壞伺服器應只留一條警告，實際 {Host.Warnings.Count}");
		T(Host.Warnings[0].Contains("bad"), $"警告應指出伺服器名：{Host.Warnings[0]}");
		T(Host.Clients.Count == 1, "只有好伺服器留下連線");
		return NIL;
	}

	public partial async Task<nil> Host_Dispose_KillsAllChildren(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		var CfgSrc = new FakeMcpCfgSrc();
		CfgSrc.Servers.Add(Server.Cfg);
		var Registry = new SvcToolRegistry([]);
		var Host = new SvcMcpHost(CfgSrc, Registry, new OptMcp{ RequestTimeout = TimeSpan.FromSeconds(10) });

		await Host.LoadAsync(default);
		var Pid = Host.Clients[0].Pid!.Value;
		T(ProcessAlive(Pid), "載入後子進程應存在");

		await Host.DisposeAsync();

		var Deadline = DateTime.UtcNow.AddSeconds(5);
		while(DateTime.UtcNow < Deadline && ProcessAlive(Pid)){
			await Task.Delay(20);
		}
		T(!ProcessAlive(Pid), $"宿主釋放後子進程應被回收，pid {Pid}");
		T(Host.Clients.Count == 0, "釋放後不該留下客戶端");
		return NIL;
	}

}
