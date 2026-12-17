//Impl: 聲明見 LlmOpenAiWire.cs。
namespace Pryts.Client.Net.Agent;

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

internal static partial class LlmOpenAiWire{
	[Doc("請求體裡的消息角色名。供應商協議用 snake_case 的小寫詞。")]
	private const str RoleSystem = "system";
	[Doc("用戶角色。")]
	private const str RoleUser = "user";
	[Doc("模型角色。")]
	private const str RoleAssistant = "assistant";
	[Doc("工具結果角色。")]
	private const str RoleTool = "tool";

	[Doc("錯誤響應體最長保留的字元數。")]
	private const i32 MaxErrBodyLen = 2000;

	public static partial str MkReqBody(LlmReq Req, str Model, bool SupportsThinking){
		var Buffer = new MemoryStream();
		using(var W = new Utf8JsonWriter(Buffer, new JsonWriterOptions{
			// 中文原樣寫出: 預設編碼器會轉成 \uXXXX, 合法但難讀、payload 也變大。
			Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		})){
			W.WriteStartObject();
			W.WriteString("model", Model);
			W.WriteBoolean("stream", true);

			// 1: 結算需要用量, 而 OpenAI 兼容協議只在要求時才在最後一個片段帶 usage。
			W.WriteStartObject("stream_options");
			W.WriteBoolean("include_usage", true);
			W.WriteEndObject();

			// 2: 消息歷史。思考欄位的回寫與否由模型能力決定(SupportsThinking)。
			W.WriteStartArray("messages");
			foreach(var Msg in Req.Msgs){
				WriteMsg(W, Msg, SupportsThinking);
			}
			W.WriteEndArray();

			// 3: 工具清單。空清單要整段省掉: 部分供應商對 `"tools":[]` 直接回 400。
			if(Req.Tools.Count > 0){
				WriteTools(W, Req.Tools);
			}

			// 4: 可選的採樣參數; 沒有指定就交給供應商默認值。
			if(Req.Temperature is f64 Temperature){
				W.WriteNumber("temperature", Temperature);
			}
			if(Req.MaxOutTokens is i32 MaxOutTokens){
				W.WriteNumber("max_tokens", MaxOutTokens);
			}
			W.WriteEndObject();
		}
		// MemoryStream 的緩衝不會改變內容, 直接取全部位元組。
		return Encoding.UTF8.GetString(Buffer.ToArray());
	}

	public static partial IList<LlmChunk> ParseSseData(str Data){
		var Result = new List<LlmChunk>();

		// 1: 事件體必須是 JSON 物件。解析不了是協議失敗, 不是「跳過就好」——
		//    靜默丟棄會讓模型的一句話被吞掉而無從察覺。
		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Data);
		} catch(JsonException Ex){
			throw new LlmCallErr(
				ELlmErrKind.Protocol, false
				, $"malformed stream event: {Ex.Message}", null, Ex
			);
		}

		using(Doc){
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Object){
				throw new LlmCallErr(ELlmErrKind.Protocol, false, "stream event is not a JSON object");
			}

			// 2: 有的代理用 200 + error 事件表示失敗, 這種也要當失敗處理。
			if(Root.TryGetProperty("error", out var Err) && Err.ValueKind == JsonValueKind.Object){
				throw MkErrFromPayload(Err);
			}

			// 3: 增量與結束原因都在 choices 裡。
			if(Root.TryGetProperty("choices", out var Choices) && Choices.ValueKind == JsonValueKind.Array){
				foreach(var Choice in Choices.EnumerateArray()){
					ParseChoice(Choice, Result);
				}
			}

			// 4: 用量可能在串流中途出現, 也可能在最後一個 choices 為空的片段裡。
			if(Root.TryGetProperty("usage", out var Usage) && Usage.ValueKind == JsonValueKind.Object){
				var Chunk = MkUsageChunk(Usage);
				if(Chunk is not null){
					Result.Add(Chunk);
				}
			}
		}
		return Result;
	}

	public static partial void ParseErrBody(str Body, out str Msg, out bool Refused){
		Msg = Truncate(Body, MaxErrBodyLen);
		Refused = ContainsContentFilter(Body);
		if(str.IsNullOrWhiteSpace(Body)){
			return;
		}
		try{
			using var Doc = JsonDocument.Parse(Body);
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Object){
				return;
			}
			// 1: 標準錯誤包絡 `{ "error": { "message": …, "type": …, "code": … } }`。
			if(Root.TryGetProperty("error", out var Err)){
				if(Err.ValueKind == JsonValueKind.String){
					Msg = Err.GetString() ?? Msg;
					return;
				}
				if(Err.ValueKind != JsonValueKind.Object){
					return;
				}
				var Code = ReadStr(Err, "code");
				var Type = ReadStr(Err, "type");
				var ErrMsg = ReadStr(Err, "message");
				if(!str.IsNullOrWhiteSpace(ErrMsg)){
					Msg = ErrMsg;
				}
				Refused = Refused || ContainsContentFilter(Code) || ContainsContentFilter(Type);
				return;
			}
			// 2: 少數網關把訊息放在頂層 `message`。
			var TopMsg = ReadStr(Root, "message");
			if(!str.IsNullOrWhiteSpace(TopMsg)){
				Msg = TopMsg;
			}
		} catch(JsonException){
			// 響應體不是 JSON(例如網關回 HTML): 保留原文, 這不影響失敗分類。
		}
	}

	private static partial void WriteMsg(Utf8JsonWriter W, LlmMsg Msg, bool SupportsThinking){
		W.WriteStartObject();
		switch(Msg.Role){
			case EMsgRole.System:
				W.WriteString("role", RoleSystem);
				W.WriteString("content", Msg.Text ?? "");
				break;

			case EMsgRole.User:
				W.WriteString("role", RoleUser);
				// 有圖片時內容要變成陣列; 沒有就保持最簡單的字串形態。
				if(Msg.Images is { Count: > 0 }){
					WriteUserContent(W, Msg);
				} else {
					W.WriteString("content", Msg.Text ?? "");
				}
				break;

			case EMsgRole.Assistant:
				W.WriteString("role", RoleAssistant);
				W.WriteString("content", Msg.Text ?? "");
				// 只有需要回放思考時才填 Thinking; 正常對話歷史不帶, 免得模型把自己的舊思路當新輸入。
				// *按能力剝離*: `reasoning_content` 是 DeepSeek 一系的私有欄位,
				// 嚴格的 OpenAI 兼容端會因未知欄位回 400——支援旗標為假時整段剝離,
				// 歷史裏的思考對話在無關模型上等於普通對話, 不炸請求。
				if(SupportsThinking && !str.IsNullOrEmpty(Msg.Thinking)){
					W.WriteString("reasoning_content", Msg.Thinking);
				}
				if(Msg.ToolCalls is { Count: > 0 }){
					W.WriteStartArray("tool_calls");
					foreach(var Call in Msg.ToolCalls){
						WriteToolCall(W, Call);
					}
					W.WriteEndArray();
				}
				break;

			case EMsgRole.Tool:
				W.WriteString("role", RoleTool);
				// 協議靠這個 id 把結果配回某一次調用, 少了它供應商會回 400。
				W.WriteString("tool_call_id", Msg.ToolCallId ?? "");
				// 工具名不進協議: 供應商按 tool_call_id 對應, 多送反而可能被拒。
				// IsToolError 也不進協議(OpenAI 兼容協議沒有這個欄位), 失敗語義由正文表達。
				W.WriteString("content", Msg.ToolContent ?? "");
				break;

			default:
				throw new LlmCallErr(ELlmErrKind.Config, false, $"unsupported message role: {Msg.Role}");
		}
		W.WriteEndObject();
	}

	private static partial void WriteUserContent(Utf8JsonWriter W, LlmMsg Msg){
		W.WriteStartArray("content");
		// 1: 文字部分可以沒有(純圖片訊息), 有才寫。
		if(!str.IsNullOrEmpty(Msg.Text)){
			W.WriteStartObject();
			W.WriteString("type", "text");
			W.WriteString("text", Msg.Text);
			W.WriteEndObject();
		}
		// 2: 圖片按協議形狀: `{"type":"image_url","image_url":{"url":"data:…"}}`。
		if(Msg.Images is not null){
			foreach(var Img in Msg.Images){
				W.WriteStartObject();
				W.WriteString("type", "image_url");
				W.WriteStartObject("image_url");
				W.WriteString("url", MkDataUrl(Img));
				W.WriteEndObject();
				W.WriteEndObject();
			}
		}
		W.WriteEndArray();
	}

	private static partial void WriteToolCall(Utf8JsonWriter W, ToolCall Call){
		W.WriteStartObject();
		W.WriteString("id", Call.Id);
		W.WriteString("type", "function");
		W.WriteStartObject("function");
		W.WriteString("name", Call.Name);
		// 原樣帶模型給過的 JSON 字串: 那是工具自己校驗的資料, 本層不重寫也不美化。
		W.WriteString("arguments", Call.ArgsJson);
		W.WriteEndObject();
		W.WriteEndObject();
	}

	private static partial void WriteTools(Utf8JsonWriter W, IList<ToolDef> Tools){
		W.WriteStartArray("tools");
		foreach(var Def in Tools){
			W.WriteStartObject();
			W.WriteString("type", "function");
			W.WriteStartObject("function");
			W.WriteString("name", Def.Name);
			W.WriteString("description", Def.Description);
			// 參數 Schema 是原始 JSON 字串, 解析後原樣寫進 parameters, 不包成字串。
			W.WritePropertyName("parameters");
			using(var Schema = ParseSchema(Def)){
				Schema.RootElement.WriteTo(W);
			}
			W.WriteEndObject();
			W.WriteEndObject();
		}
		W.WriteEndArray();
	}

	private static partial void ParseChoice(JsonElement Choice, IList<LlmChunk> Result){
		if(Choice.ValueKind != JsonValueKind.Object){
			return;
		}

		// 1: 增量內容。content 與 reasoning_content 分開映射, 界面才能把思考畫成另一路。
		if(Choice.TryGetProperty("delta", out var Delta) && Delta.ValueKind == JsonValueKind.Object){
			if(TryGetNonEmptyString(Delta, "content", out var Text)){
				Result.Add(new LlmChunk{ Kind = ELlmChunk.Text, Text = Text });
			}
			if(TryGetNonEmptyString(Delta, "reasoning_content", out var Thinking)){
				Result.Add(new LlmChunk{ Kind = ELlmChunk.Thinking, Text = Thinking });
			}

			// 2: 工具調用分片。同一 index 的分片由呼叫方按序號累積成完整參數。
			if(Delta.TryGetProperty("tool_calls", out var Calls) && Calls.ValueKind == JsonValueKind.Array){
				foreach(var Call in Calls.EnumerateArray()){
					var Chunk = MkToolCallDelta(Call);
					if(Chunk is not null){
						Result.Add(Chunk);
					}
				}
			}
		}

		// 3: 結束原因。Done 片段由呼叫方在串流結束時統一發出——
		//    供應商可能在這之後還發一個用量片段, 立刻發 Done 會讓用量來不及送出。
		if(Choice.TryGetProperty("finish_reason", out var Finish) && Finish.ValueKind == JsonValueKind.String){
			var Reason = Finish.GetString();
			// 內容政策拒絕是終態且不可重試: 原樣重發只會被再拒一次。
			if(Reason == "content_filter"){
				throw new LlmCallErr(
					ELlmErrKind.ContentRefused, false
					, "provider refused the content (finish_reason=content_filter)"
				);
			}
			Result.Add(new LlmChunk{ Kind = ELlmChunk.Done, StopReason = Reason });
		}
	}

	private static partial LlmChunk? MkToolCallDelta(JsonElement Call){
		if(Call.ValueKind != JsonValueKind.Object){
			return null;
		}
		// index 是分片歸屬的唯一依據; 供應商必帶, 缺失時按 0 處理(只有一個調用的普遍情形)。
		var Index = 0;
		if(Call.TryGetProperty("index", out var IndexEl) && IndexEl.ValueKind == JsonValueKind.Number){
			Index = IndexEl.GetInt32();
		}

		str? Id = null;
		str? Name = null;
		str? Args = null;
		// 標識與函數名通常只在該調用的首個分片出現, 之後的分片只有 arguments。
		if(TryGetNonEmptyString(Call, "id", out var IdStr)){
			Id = IdStr;
		}
		if(Call.TryGetProperty("function", out var Fn) && Fn.ValueKind == JsonValueKind.Object){
			if(TryGetNonEmptyString(Fn, "name", out var NameStr)){
				Name = NameStr;
			}
			if(TryGetNonEmptyString(Fn, "arguments", out var ArgsStr)){
				Args = ArgsStr;
			}
		}
		if(Id is null && Name is null && Args is null){
			return null;
		}
		return new LlmChunk{
			Kind = ELlmChunk.ToolCallDelta,
			ToolIndex = Index,
			ToolCallId = Id,
			ToolName = Name,
			ArgsDelta = Args ?? "",
		};
	}

	private static partial LlmChunk? MkUsageChunk(JsonElement Usage){
		var Chunk = new LlmChunk{ Kind = ELlmChunk.Usage };
		var Any = false;
		if(TryGetInt64(Usage, "prompt_tokens", out var InTokens)){
			Chunk.InTokens = InTokens;
			Any = true;
		}
		if(TryGetInt64(Usage, "completion_tokens", out var OutTokens)){
			Chunk.OutTokens = OutTokens;
			Any = true;
		}
		// 快取命中數的欄位形狀各家不同; 認得就帶上, 認不得就留 null。
		if(TryGetCacheHit(Usage, out var CacheHit)){
			Chunk.CacheHitTokens = CacheHit;
			Any = true;
		}
		return Any ? Chunk : null;
	}

	private static partial bool TryGetCacheHit(JsonElement Usage, out i64 Value){
		Value = 0;
		// 1: DeepSeek 直連: 頂層的 `prompt_cache_hit_tokens`。
		if(TryGetInt64(Usage, "prompt_cache_hit_tokens", out Value)){
			return true;
		}
		// 2: OpenAI 兼容網關: `prompt_tokens_details.cached_tokens`。
		if(Usage.TryGetProperty("prompt_tokens_details", out var Details)
			&& Details.ValueKind == JsonValueKind.Object
			&& TryGetInt64(Details, "cached_tokens", out Value)
		){
			return true;
		}
		return false;
	}

	private static partial LlmCallErr MkErrFromPayload(JsonElement Err){
		var Code = ReadStr(Err, "code");
		var Type = ReadStr(Err, "type");
		var Msg = ReadStr(Err, "message") ?? "provider returned an error event";
		var Refused = ContainsContentFilter(Code) || ContainsContentFilter(Type) || ContainsContentFilter(Msg);
		if(Refused){
			return new LlmCallErr(ELlmErrKind.ContentRefused, false, Msg);
		}
		return new LlmCallErr(ELlmErrKind.Protocol, false, Msg);
	}

	private static partial str MkDataUrl(ImgIn Img){
		return $"data:{Img.MediaType};base64,{Img.Base64}";
	}

	private static partial JsonDocument ParseSchema(ToolDef Def){
		try{
			return JsonDocument.Parse(Def.ParamsSchemaJson);
		} catch(JsonException Ex){
			// 工具聲明寫壞是程式缺陷, 不該悄悄換成空 Schema 讓模型亂調用。
			throw new LlmCallErr(
				ELlmErrKind.Config, false
				, $"tool '{Def.Name}' has invalid {nameof(ToolDef.ParamsSchemaJson)}: {Ex.Message}", null, Ex
			);
		}
	}

	private static partial bool TryGetNonEmptyString(JsonElement Obj, str Name, out str Value){
		Value = "";
		if(!Obj.TryGetProperty(Name, out var El) || El.ValueKind != JsonValueKind.String){
			return false;
		}
		var S = El.GetString();
		if(str.IsNullOrEmpty(S)){
			return false;
		}
		Value = S;
		return true;
	}

	private static partial bool TryGetInt64(JsonElement Obj, str Name, out i64 Value){
		Value = 0;
		if(!Obj.TryGetProperty(Name, out var El) || El.ValueKind != JsonValueKind.Number){
			return false;
		}
		return El.TryGetInt64(out Value);
	}

	private static partial str? ReadStr(JsonElement Obj, str Name){
		if(!Obj.TryGetProperty(Name, out var El) || El.ValueKind != JsonValueKind.String){
			return null;
		}
		return El.GetString();
	}

	private static partial bool ContainsContentFilter(str? Text){
		if(str.IsNullOrEmpty(Text)){
			return false;
		}
		// 各家的寫法不完全一致(有的放 code, 有的放 type), 統一按子串認。
		return Text.Contains("content_filter", StringComparison.OrdinalIgnoreCase);
	}

	private static partial str Truncate(str Text, i32 Max){
		if(Text.Length <= Max){
			return Text;
		}
		return Text[..Max] + "…";
	}
}
