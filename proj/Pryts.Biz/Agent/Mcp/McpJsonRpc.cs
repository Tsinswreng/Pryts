namespace Pryts.Biz.Agent.Mcp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
JSON-RPC 2.0 訊息的組裝。

*為何自己寫*: 專案是 AOT, 反射式序列化會被裁剪; 而 JSON-RPC 的外殼只有四個欄位,
用 `Utf8JsonWriter` 手寫最短也最可控。`params` 由調用方給原始 JSON,
故這裡不必為每個方法各寫一個 DTO。

*一行一條*: MCP 的 stdio 傳輸規定訊息之間用換行分隔, 故輸出一律不帶縮排。
""")]
public static partial class McpJsonRpc{
	[Doc("當前穩定的協議版本字串。")]
	public const str ProtocolVersion = "2024-11-05";

	[Doc("方法不存在(伺服器向客戶端發請求時, 我們只支援通知)。")]
	public const i32 MethodNotFound = -32601;

	[Doc($$"""
	組一個請求。
	#Prm[{{nameof(Id)}}][請求 id; 同一連線內單調遞增。]
	#Prm[{{nameof(Method)}}][方法名, 例如 `initialize`。]
	#Prm[{{nameof(ParamsJson)}}][`params` 的原始 JSON; null 表示不帶。]
	#Rtn[單行 JSON。]
	""")]
	public static partial str MkRequest(i64 Id, str Method, str? ParamsJson);

	[Doc($$"""
	組一個通知(沒有 id, 不等回應)。
	#Prm[{{nameof(Method)}}][方法名, 例如 `notifications/initialized`。]
	#Prm[{{nameof(ParamsJson)}}][`params` 的原始 JSON; null 表示不帶。]
	#Rtn[單行 JSON。]
	""")]
	public static partial str MkNotification(str Method, str? ParamsJson);

	[Doc($$"""
	組一個錯誤回應(用於回應伺服器發來的請求)。
	#Prm[{{nameof(Id)}}][對應的請求 id。]
	#Prm[{{nameof(Code)}}][JSON-RPC 錯誤碼。]
	#Prm[{{nameof(Message)}}][錯誤訊息。]
	#Rtn[單行 JSON。]
	""")]
	public static partial str MkErrorResponse(i64 Id, i32 Code, str Message);

	[Doc($$"""
	組 `initialize` 的參數。
	#Prm[{{nameof(ClientName)}}][客戶端名。]
	#Prm[{{nameof(ClientVersion)}}][客戶端版本。]
	#Rtn[`params` 的 JSON。]
	""")]
	public static partial str MkInitializeParams(str ClientName, str ClientVersion);

	[Doc($$"""
	組 `tools/call` 的參數。
	#Prm[{{nameof(ToolName)}}][伺服器側的工具名(不含前綴)。]
	#Prm[{{nameof(ArgsJson)}}][模型給的參數 JSON, 必須是物件。]
	#Rtn[`params` 的 JSON。]
	""")]
	public static partial str MkCallToolParams(str ToolName, str ArgsJson);

	[Doc($$"""
	組 `tools/list` 的參數。
	#Prm[{{nameof(Cursor)}}][分頁游標; null 表示第一頁。]
	#Rtn[`params` 的 JSON。]
	""")]
	public static partial str MkListToolsParams(str? Cursor);

	[Doc("用給定的寫入動作組一個單行 JSON 物件。")]
	private static partial str MkMessage(Action<Utf8JsonWriter> WriteBody);

	[Doc("有 params 才寫; null 表示這個方法不吃參數。")]
	private static partial void WriteParams(Utf8JsonWriter W, str? ParamsJson);
}
