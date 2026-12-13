//Impl: 聲明見 McpJsonRpc.cs。
namespace Pryts.Biz.Agent.Mcp;

using System.Text;
using System.Text.Json;

public static partial class McpJsonRpc{
	public static partial str MkRequest(i64 Id, str Method, str? ParamsJson){
		return MkMessage(W => {
			W.WriteString("jsonrpc", "2.0");
			W.WriteNumber("id", Id);
			W.WriteString("method", Method);
			WriteParams(W, ParamsJson);
		});
	}

	public static partial str MkNotification(str Method, str? ParamsJson){
		return MkMessage(W => {
			W.WriteString("jsonrpc", "2.0");
			W.WriteString("method", Method);
			WriteParams(W, ParamsJson);
		});
	}

	public static partial str MkErrorResponse(i64 Id, i32 Code, str Message){
		return MkMessage(W => {
			W.WriteString("jsonrpc", "2.0");
			W.WriteNumber("id", Id);
			W.WriteStartObject("error");
			W.WriteNumber("code", Code);
			W.WriteString("message", Message);
			W.WriteEndObject();
		});
	}

	public static partial str MkInitializeParams(str ClientName, str ClientVersion){
		return MkMessage(W => {
			W.WriteString("protocolVersion", ProtocolVersion);
			// 空物件: 客戶端不提供取樣、roots 等能力; 明確寫出來比省略更清楚。
			W.WriteStartObject("capabilities");
			W.WriteEndObject();
			W.WriteStartObject("clientInfo");
			W.WriteString("name", ClientName);
			W.WriteString("version", ClientVersion);
			W.WriteEndObject();
		});
	}

	public static partial str MkCallToolParams(str ToolName, str ArgsJson){
		return MkMessage(W => {
			W.WriteString("name", ToolName);
			W.WritePropertyName("arguments");
			// 參數已在調用前驗證過是 JSON 物件; 原樣透傳, 不重寫也不美化。
			W.WriteRawValue(ArgsJson);
		});
	}

	public static partial str MkListToolsParams(str? Cursor){
		if(str.IsNullOrEmpty(Cursor)){
			return "{}";
		}
		return MkMessage(W => W.WriteString("cursor", Cursor));
	}

	private static partial str MkMessage(Action<Utf8JsonWriter> WriteBody){
		var Buffer = new MemoryStream();
		using(var W = new Utf8JsonWriter(Buffer)){
			W.WriteStartObject();
			WriteBody(W);
			W.WriteEndObject();
		}
		return Encoding.UTF8.GetString(Buffer.ToArray());
	}

	private static partial void WriteParams(Utf8JsonWriter W, str? ParamsJson){
		if(ParamsJson is null){
			return;
		}
		W.WritePropertyName("params");
		W.WriteRawValue(ParamsJson);
	}
}
