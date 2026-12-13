namespace Pryts.Biz.Agent.Mcp;

using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
把設定裡的全部 MCP 伺服器連上, 並把工具掛進 {{nameof(IToolRegistry)}}。

*單一伺服器失敗不拖垮全域*: 每個伺服器各自 try/catch, 失敗只記一條
{{nameof(Warnings)}}; 其餘伺服器照常提供工具——一個壞掉的 MCP 設定不該讓整個轡起不來。

*生命週期*: {{nameof(LoadAsync)}} 之後子進程一直活著; 宿主退出時呼叫
{{nameof(DisposeAsync)}} 一次收掉全部子進程(含孫進程)。
""")]
public partial class SvcMcpHost : IMcpHost, IAsyncDisposable{
	[Doc("伺服器清單的來源; 由宿主提供。")]
	public IMcpCfgSrc CfgSrc {get;set;}

	[Doc("工具註冊表; 連上的工具直接加進 All。")]
	public IToolRegistry Registry {get;set;}

	[Doc("逾時與命名策略。")]
	public OptMcp Opt {get;set;}

	[Doc("已連上的客戶端; 退出時逐個回收。")]
	public IList<SvcMcpClient> Clients {get;} = [];

	[Doc("載入過程中的警告(啟動失敗、重名、設定不全); 不影響其他伺服器。")]
	public IList<str> Warnings {get;} = [];

	[Doc($$"""
	建立宿主。
	#Prm[{{nameof(CfgSrc)}}][伺服器清單來源。]
	#Prm[{{nameof(Registry)}}][工具註冊表。]
	#Prm[{{nameof(Opt)}}][策略選項。]
	""")]
	public partial SvcMcpHost(IMcpCfgSrc CfgSrc, IToolRegistry Registry, OptMcp Opt);

	[Doc($$"""
	連上清單裡的全部伺服器並掛上工具。
	#Prm[{{nameof(Ct)}}][取消; 已連上的伺服器在例外時仍由呼叫方負責釋放。]
	""")]
	public partial Task LoadAsync(CT Ct);

	[Doc("回收全部子進程; 重複呼叫無害。")]
	public partial ValueTask DisposeAsync();

	[Doc("啟動一個伺服器並完成握手; 失敗時先回收再拋。")]
	private partial Task<SvcMcpClient> ConnectAsync(McpServerCfg Cfg, CT Ct);
}
