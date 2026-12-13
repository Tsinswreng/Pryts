namespace Pryts.Biz.LocalClient;

using Pryts.Biz.Agent.Mcp;
using Tsinswreng.CsCore;

[Doc($$"""
無界面啟動流程: 把 MCP 伺服器接上、退出時收掉。

*為何獨立成類*: 桌面頭與 ACP 頭都要做同樣兩件事; 各自寫在 Main 裡就會出現
「某一邊忘了 Stop」而留下孤兒子進程。

*失敗不阻斷*: 單個伺服器的失敗已由 {{nameof(SvcMcpHost)}} 降級成警告;
萬一整份載入拋出(例如設定來源壞掉), 這裡也只記警告, 讓應用照常起得來。
""")]
public static partial class LocalClientBoot{
	[Doc($$"""
	載入 MCP 伺服器; 任何失敗只記警告。
	#Prm[{{nameof(Host)}}][MCP 宿主; 由容器取得。]
	#Prm[{{nameof(Ct)}}][取消; 取消時原樣往上拋, 其餘失敗吞成警告。]
	#Rtn[`NIL`。]
	""")]
	public static partial Task<nil> Start(IMcpHost Host, CT Ct);

	[Doc($$"""
	回收 MCP 子進程; 任何失敗只記警告。
	#Prm[{{nameof(Host)}}][MCP 宿主。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[`NIL`。]
	""")]
	public static partial Task<nil> Stop(IMcpHost Host, CT Ct);
}
