namespace Pryts.Biz.Agent.Mcp;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;

[Doc("""
MCP 的依賴注入裝配。

*配置由宿主給*: 伺服器清單隨部署而異, 故本方法收一個 `IMcpCfgSrc`,
由宿主(設定模組、測試)實現; 本層不認識配置檔格式。

*為何要呼叫 LoadAsync*: 工具是執行期向伺服器問來的, 不能在註冊容器時就固定;
宿主在啟動流程裡 `await host.LoadAsync(ct)` 一次即可, 退出時 `DisposeAsync`。

*呼叫時機*: 必須在解析 `IToolRegistry` 之前註冊, 否則宿主拿不到同一個註冊表。
""")]
public static partial class DiMcp{
	[Doc($$"""
	註冊 MCP 客戶端宿主與選項。
	#Prm[{{nameof(Cfg)}}][伺服器清單來源。]
	#Rtn[同一個 `IServiceCollection`, 便於串接。]
	""")]
	public static partial IServiceCollection SetupMcp(this IServiceCollection z, IMcpCfgSrc Cfg);
}
