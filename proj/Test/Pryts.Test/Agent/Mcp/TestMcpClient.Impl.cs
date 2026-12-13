//Impl: 聲明見 TestMcpClient.cs。
namespace Pryts.Test.Agent.Mcp;

using System.Diagnostics;
using Pryts.Biz.Agent.Mcp;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

public partial class TestMcpTools{
	public partial void RegisterClient(){
		this.AddTestCase(nameof(Client_InitializeAndListTools), Client_InitializeAndListTools!);
		this.AddTestCase(nameof(Client_CallTool_ReturnsText), Client_CallTool_ReturnsText!);
		this.AddTestCase(nameof(Client_CallTool_IsError_ReturnsErr), Client_CallTool_IsError_ReturnsErr!);
		this.AddTestCase(nameof(Client_RecordsServerNotification), Client_RecordsServerNotification!);
		this.AddTestCase(nameof(Client_StartFailure_Throws), Client_StartFailure_Throws!);
		this.AddTestCase(nameof(Client_Dispose_KillsChildProcess), Client_Dispose_KillsChildProcess!);
		this.AddTestCase(nameof(Tool_NamePrefixed_SchemaPassThrough), Tool_NamePrefixed_SchemaPassThrough!);
		this.AddTestCase(nameof(Tool_ReadOnly_Blocked), Tool_ReadOnly_Blocked!);
	}

	public partial async Task<nil> Client_InitializeAndListTools(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		await using var Client = await StartClient(Server);

		var Tools = await Client.ListToolsAsync(default);

		T(Client.IsRunning, "握手後子進程應仍在跑");
		T(Tools.Count == 2, $"應有兩個工具，實際 {Tools.Count}");
		T(Tools[0].Name == "echo", $"第一個工具應為 echo，實際 {Tools[0].Name}");
		T(Tools[0].Description == "Echo text", "工具說明應原樣帶回");
		T(Tools[0].InputSchemaJson.Contains("\"text\""), $"參數 Schema 應原樣帶回：{Tools[0].InputSchemaJson}");
		T(Tools[1].Name == "fail", "第二個工具應為 fail");
		return NIL;
	}

	public partial async Task<nil> Client_CallTool_ReturnsText(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		await using var Client = await StartClient(Server);

		var Out = await Client.CallToolAsync("echo", """{"text":"hi"}""", default);

		T(!Out.IsError, $"呼叫不該失敗：{Out.Content}");
		T(Out.Content == "echo:ok", $"應回伺服器給的文字，實際 `{Out.Content}`");
		return NIL;
	}

	public partial async Task<nil> Client_CallTool_IsError_ReturnsErr(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		await using var Client = await StartClient(Server);

		var Out = await Client.CallToolAsync("fail", "{}", default);

		T(Out.IsError, "isError 應映射成失敗的工具結果");
		T(Out.Content == "boom", $"應保留伺服器訊息，實際 `{Out.Content}`");
		return NIL;
	}

	public partial async Task<nil> Client_RecordsServerNotification(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		await using var Client = await StartClient(Server);

		await Client.CallToolAsync("echo", """{"text":"hi"}""", default);

		// 通知是非同步到達的; 等一小段讓讀取迴圈處理完。
		var Deadline = DateTime.UtcNow.AddSeconds(5);
		while(DateTime.UtcNow < Deadline && !Client.Notifications.Any(N => N.Contains("notifications/message", StringComparison.Ordinal))){
			await Task.Delay(20);
		}
		T(
			Client.Notifications.Any(N => N.Contains("notifications/message", StringComparison.Ordinal))
			,"伺服器通知應被記錄"
		);
		// 通知不該讓後續請求失敗。
		var Out = await Client.CallToolAsync("echo", """{"text":"again"}""", default);
		T(!Out.IsError, "收到通知後仍應能正常呼叫");
		return NIL;
	}

	public partial async Task<nil> Client_StartFailure_Throws(obj? O){
		var T = Assert.IsTrue;
		var Cfg = new McpServerCfg{
			Name = "bad",
			Command = System.IO.Path.Combine(
				System.IO.Path.GetTempPath()
				,"definitely-not-a-command-" + Guid.NewGuid().ToString("N")
			),
		};
		await using var Client = new SvcMcpClient(Cfg, new OptMcp{ RequestTimeout = TimeSpan.FromSeconds(5) }, null);

		var Thrown = false;
		try{
			await Client.StartAsync(default);
		} catch(McpErr Ex){
			Thrown = true;
			T(Ex.Message.Contains("bad"), $"錯誤訊息應帶伺服器名：{Ex.Message}");
		}
		T(Thrown, "命令不存在時應拋 McpErr");
		T(!Client.IsRunning, "啟動失敗後不該殘留子進程");
		return NIL;
	}

	public partial async Task<nil> Client_Dispose_KillsChildProcess(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		var Client = await StartClient(Server);
		var Pid = Client.Pid!.Value;
		T(ProcessAlive(Pid), "啟動後子進程應存在");

		await Client.DisposeAsync();

		// 殺進程是非同步的; 給作業系統一點時間回收。
		var Deadline = DateTime.UtcNow.AddSeconds(5);
		while(DateTime.UtcNow < Deadline && ProcessAlive(Pid)){
			await Task.Delay(20);
		}
		T(!ProcessAlive(Pid), $"釋放後子進程應被回收，pid {Pid}");
		T(!Client.IsRunning, "釋放後不該再回報執行中");
		return NIL;
	}

	public partial async Task<nil> Tool_NamePrefixed_SchemaPassThrough(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		await using var Client = await StartClient(Server);
		var Infos = await Client.ListToolsAsync(default);

		var Tool = new McpTool("fake", Infos[0], Client);

		T(Tool.Def.Name == "mcp__fake__echo", $"工具名應加前綴，實際 `{Tool.Def.Name}`");
		T(Tool.Def.Description == "Echo text", "說明應原樣透傳");
		T(Tool.Def.ParamsSchemaJson == Infos[0].InputSchemaJson, "參數 Schema 應原樣透傳");
		return NIL;
	}

	public partial async Task<nil> Tool_ReadOnly_Blocked(obj? O){
		var T = Assert.IsTrue;
		await using var Server = new FakeMcpServer("fake");
		await using var Client = await StartClient(Server);
		var Infos = await Client.ListToolsAsync(default);
		var Tool = new McpTool("fake", Infos[0], Client);

		var Out = await Tool.Run(
			new ToolCall{ Name = Tool.Def.Name, ArgsJson = """{"text":"hi"}""" }
			,new Pryts.Test.Agent.Web.FakeToolCtx{ Perm = EPermMode.ReadOnly }
			,default
		);

		T(Out.IsError, "只讀模式下 MCP 工具應被拒絕");
		T(Out.Content.Contains("read-only"), $"錯誤訊息應說明原因：{Out.Content}");
		return NIL;
	}

	private static partial async Task<SvcMcpClient> StartClient(FakeMcpServer Server){
		var Client = new SvcMcpClient(
			Server.Cfg
			,new OptMcp{ RequestTimeout = TimeSpan.FromSeconds(10) }
			,null
		);
		await Client.StartAsync(default);
		return Client;
	}

	[Doc("進程是否還活著; 已結束或不存在時回 false。")]
	private static partial bool ProcessAlive(i32 Pid){
		try{
			using var P = Process.GetProcessById(Pid);
			return !P.HasExited;
		} catch(ArgumentException){
			// 找不到進程就是已經結束並被作業系統回收。
			return false;
		}
	}
}
