namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
MCP 協議或傳輸層的失敗。

*為何用例外*: 啟動失敗、請求逾時、JSON-RPC 錯誤都必須中斷當前這一步;
但對模型而言它們都是「工具失敗」, 由 {{nameof(McpTool)}} 統一轉成
{{nameof(Pryts.Core.Tools.ToolOut)}}, 不讓例外逃到循環外。
""")]
public sealed partial class McpErr : Exception{
	[Doc("JSON-RPC 錯誤碼; 不是協議錯誤(啟動失敗、逾時)時為 null。")]
	public i32? Code {get;}

	[Doc($$"""
	建立一個沒有協議錯誤碼的失敗。
	#Prm[{{nameof(Message)}}][人類可讀的原因。]
	#Prm[{{nameof(Inner)}}][底層例外; 沒有就給 null。]
	""")]
	public partial McpErr(str Message, Exception? Inner = null);

	[Doc($$"""
	建立一個協議錯誤。
	#Prm[{{nameof(Code)}}][JSON-RPC 錯誤碼。]
	#Prm[{{nameof(Message)}}][伺服器給的訊息。]
	#Prm[{{nameof(Inner)}}][底層例外; 沒有就給 null。]
	""")]
	public partial McpErr(i32 Code, str Message, Exception? Inner = null);
}
