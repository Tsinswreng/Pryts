namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
MCP 工具掛進註冊表時的名字。

*為何要前綴*: 兩個伺服器可能都叫 `search`; 工具名在模型那一側必須全域唯一,
故最終形如 `mcp__{伺服器}__{工具}`。

*為何要清洗*: 伺服器名與工具名由外部設定/外部程式決定, 可能含空白或奇怪字元;
部分供應商只接受 `[A-Za-z0-9_-]`, 故一律替換成底線並限制長度。
""")]
public static partial class McpToolName{
	[Doc("前綴與各段之間的分隔符; 雙底線在模型側是合法字元。")]
	public const str Sep = "__";

	[Doc($$"""
	算出掛進註冊表的工具名。
	#Prm[{{nameof(Prefix)}}][前綴, 例如 `mcp`。]
	#Prm[{{nameof(Server)}}][伺服器名。]
	#Prm[{{nameof(Tool)}}][伺服器側的工具名。]
	#Prm[{{nameof(MaxLen)}}][長度上限; 超過就截斷。]
	#Rtn[清洗並截斷後的名字。]
	""")]
	public static partial str Mk(str Prefix, str Server, str Tool, i32 MaxLen);

	[Doc("把一段名字清洗成 `[A-Za-z0-9_-]`; 空段回 `x`, 避免出現連續分隔符。")]
	private static partial str Sanitize(str Text);
}
