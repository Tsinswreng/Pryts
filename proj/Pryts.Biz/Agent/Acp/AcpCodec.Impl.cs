namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpCodec)}} 的實現。")]
public static partial class AcpCodec {
	public static partial AcpInMsg Parse(str Text) {
		// 1: 先當 JSON 解; 這一步失敗就是 -32700, 連是不是請求都還不知道。
		JsonDocument Doc;
		try {
			Doc = JsonDocument.Parse(Text);
		} catch (JsonException Ex) {
			return AcpInMsg.Invalid(AcpErrCode.ParseError, $"Invalid JSON: {Ex.Message}");
		}

		using (Doc) {
			var Root = Doc.RootElement;
			// 2: 頂層必須是物件, 且 jsonrpc 必須正好是 "2.0"。
			if (Root.ValueKind != JsonValueKind.Object) {
				return AcpInMsg.Invalid(AcpErrCode.InvalidRequest, "A JSON-RPC message must be an object.");
			}
			if (!Root.TryGetProperty(AcpWire.Jsonrpc, out var Version)
				|| Version.ValueKind != JsonValueKind.String
				|| Version.GetString() != AcpWire.JsonrpcVersion) {
				return AcpInMsg.Invalid(
					AcpErrCode.InvalidRequest,
					$"The \"{AcpWire.Jsonrpc}\" member must be the string \"{AcpWire.JsonrpcVersion}\"."
				);
			}

			// 3: 先取 id 與 params 的原樣克隆; 之後文件一釋放, 這兩個仍然有效。
			var HasId = Root.TryGetProperty(AcpWire.Id, out var IdRaw);
			var Id = HasId ? IdRaw.Clone() : default;
			if (HasId && !IsLegalId(IdRaw)) {
				return AcpInMsg.Invalid(AcpErrCode.InvalidRequest, "The \"id\" member must be a string, a number, or null.");
			}
			JsonElement? Params = null;
			if (Root.TryGetProperty(AcpWire.Params, out var ParamsRaw)) {
				if (ParamsRaw.ValueKind != JsonValueKind.Object) {
					return AcpInMsg.Invalid(AcpErrCode.InvalidRequest, "The \"params\" member must be an object.");
				}
				Params = ParamsRaw.Clone();
			}

			// 4: 有 method 就是請求(有 id)或通知(無 id); method 型別不對即不合法。
			if (Root.TryGetProperty(AcpWire.Method, out var MethodRaw)) {
				if (MethodRaw.ValueKind != JsonValueKind.String) {
					return AcpInMsg.Invalid(AcpErrCode.InvalidRequest, "The \"method\" member must be a string.");
				}
				var Method = MethodRaw.GetString() ?? "";
				if (Method.Length == 0) {
					return AcpInMsg.Invalid(AcpErrCode.InvalidRequest, "The \"method\" member must not be empty.");
				}
				return new AcpInMsg {
					Kind = HasId ? EAcpInKind.Request : EAcpInKind.Notification,
					HasId = HasId,
					Id = Id,
					Method = Method,
					Params = Params,
				};
			}

			// 5: 沒有 method: 只可能是對本端請求的回應, 且 result 與 error 恰好出現一個。
			var HasResult = Root.TryGetProperty(AcpWire.Result, out _);
			var HasError = Root.TryGetProperty(AcpWire.Error, out _);
			if (HasId && HasResult != HasError) {
				return new AcpInMsg { Kind = EAcpInKind.Response, HasId = true, Id = Id };
			}

			// 6: 其餘組合都不符合任何一種訊息形狀。
			return AcpInMsg.Invalid(
				AcpErrCode.InvalidRequest,
				"A JSON-RPC message must carry either a \"method\" or exactly one of \"result\" and \"error\"."
			);
		}
	}

	[Doc("""
	判斷 id 的型別是否合法: 字串、數字、或 null。

	*為何允許 null*: JSON-RPC 說不建議, 但沒有禁止; 收到就原樣抄回, 比擅自換一個 id 誠實。

	#Prm[Id][待判定的 id 元素]
	#Rtn[合法為真]
	""")]
	static bool IsLegalId(JsonElement Id) {
		return Id.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.Null;
	}

	public static partial str MkResult(JsonElement Id, str ResultJson) {
		// 1: 固定外殼 + id 原樣 + result 原樣; result 由處理器用寫入器產生, 故不再驗證。
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.Jsonrpc, AcpWire.JsonrpcVersion);
			W.WritePropertyName(AcpWire.Id);
			WriteId(W, Id);
			W.WritePropertyName(AcpWire.Result);
			AcpJson.WriteRaw(W, ResultJson);
			W.WriteEndObject();
		});
	}

	public static partial str MkErr(JsonElement Id, i32 Code, str Message, str? DataJson = null) {
		// 1: 錯誤物件按協議給 code 與 message; data 只有呼叫方明確要給時才寫。
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.Jsonrpc, AcpWire.JsonrpcVersion);
			W.WritePropertyName(AcpWire.Id);
			WriteId(W, Id);
			W.WriteStartObject(AcpWire.Error);
			W.WriteNumber(AcpWire.Code, Code);
			W.WriteString(AcpWire.Message, Message);
			if (DataJson is not null) {
				W.WritePropertyName(AcpWire.Data);
				AcpJson.WriteRaw(W, DataJson);
			}
			W.WriteEndObject();
			W.WriteEndObject();
		});
	}

	public static partial str MkNotification(str Method, str ParamsJson) {
		// 1: 通知沒有 id, 也永遠不該有回應。
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.Jsonrpc, AcpWire.JsonrpcVersion);
			W.WriteString(AcpWire.Method, Method);
			W.WritePropertyName(AcpWire.Params);
			AcpJson.WriteRaw(W, ParamsJson);
			W.WriteEndObject();
		});
	}

	public static partial void WriteId(Utf8JsonWriter Writer, JsonElement Id) {
		// 1: Undefined 只會出現在「解析失敗、根本沒有 id」的場合; JSON-RPC 要求此時寫 null。
		if (Id.ValueKind == JsonValueKind.Undefined) {
			Writer.WriteNullValue();
			return;
		}
		// 2: 其餘原樣抄: 字串還是字串, 數字還是同一個數字, null 還是 null。
		Id.WriteTo(Writer);
	}
}
