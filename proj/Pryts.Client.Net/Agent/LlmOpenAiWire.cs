namespace Pryts.Client.Net.Agent;

using System.Text.Json;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc("""
OpenAI 兼容協議的線上格式: 一邊把請求組成 JSON, 一邊把 SSE 事件體映射成串流片段。

*為何自己寫 JSON 而不走序列化器*: 這是 AOT 專案, 反射式序列化會被裁剪掉;
而請求和流事件的形狀都由供應商協議定死, 用 `Utf8JsonWriter`／`JsonDocument` 手寫最省事,
也不必為了一次請求在契約層註冊一堆 DTO。
""")]
internal static partial class LlmOpenAiWire{
	[Doc($$"""
	把請求組成 OpenAI 兼容的 JSON 請求體。
	#Prm[{{nameof(Req)}}][請求內容。]
	#Prm[{{nameof(Model)}}][實際使用的模型名。]
	#Prm[{{nameof(SupportsThinking)}}][模型是否支援思考欄位的回寫; 見 WriteMsg 的說明。]
	#Rtn[請求體 JSON。]
	#Throw[{{nameof(LlmCallErr)}}][工具聲明裡的參數不是合法 JSON 時; 那屬於呼叫方的程式缺陷。]
	""")]
	public static partial str MkReqBody(LlmReq Req, str Model, bool SupportsThinking);

	[Doc($$"""
	解析一條 SSE `data` 的 JSON, 映射成片段。
	#Prm[{{nameof(Data)}}][`data:` 欄位的內容, 已摺疊成單一字串。]
	#Rtn[本事件產生的片段, 按到達順序; `finish_reason` 以 {{nameof(ELlmChunk.Done)}} 片段帶出, 由呼叫方在串流結束時統一發出。]
	#Throw[{{nameof(LlmCallErr)}}][事件體不是 JSON 物件、或供應商以內容政策拒絕輸出時。]
	""")]
	public static partial IList<LlmChunk> ParseSseData(str Data);

	[Doc($$"""
	解析錯誤響應體, 取出人能看懂的訊息並判斷是否為內容拒絕。
	#Prm[{{nameof(Body)}}][響應體全文。]
	#Prm[{{nameof(Msg)}}][取出的訊息; 響應體不是 JSON 時退回截斷後的原文。]
	#Prm[{{nameof(Refused)}}][是否為內容政策拒絕。]
	""")]
	public static partial void ParseErrBody(str Body, out str Msg, out bool Refused);

	[Doc("""
	寫一條消息; 角色決定哪些欄位有意義。
	Thinking 的回寫只寫進「支援思考的模型」的請求——由 SupportsThinking 參數控制,
	本類不自己判斷(能力資訊在模型清單, 不在 wire 層)。
	""")]
	private static partial void WriteMsg(Utf8JsonWriter W, LlmMsg Msg, bool SupportsThinking);

	[Doc("寫多模態用戶內容: 文字與圖片同屬一條消息, 圖片用 data URL 帶。")]
	private static partial void WriteUserContent(Utf8JsonWriter W, LlmMsg Msg);

	[Doc("寫一次工具調用; 參數原樣帶模型給過的 JSON 字串。")]
	private static partial void WriteToolCall(Utf8JsonWriter W, ToolCall Call);

	[Doc("寫工具清單; 參數 Schema 從工具聲明的 JSON 字串解析後原樣帶上。")]
	private static partial void WriteTools(Utf8JsonWriter W, IList<ToolDef> Tools);

	[Doc("解析一個 choice: 增量內容、思考、工具調用分片與結束原因。")]
	private static partial void ParseChoice(JsonElement Choice, IList<LlmChunk> Result);

	[Doc("解析一個工具調用分片; 沒有任何有效欄位時回 null。")]
	private static partial LlmChunk? MkToolCallDelta(JsonElement Call);

	[Doc("解析用量; 一個欄位都沒有時回 null。")]
	private static partial LlmChunk? MkUsageChunk(JsonElement Usage);

	[Doc("""
	取快取命中的輸入 token 數。

	*兩種形狀都要認*: DeepSeek 直連把命中數放在 `prompt_cache_hit_tokens`;
	OpenAI 兼容的網關(nextco 等)放在 `prompt_tokens_details.cached_tokens`。
	只認一種就會讓另一種永遠顯示「沒有快取」。
	""")]
	private static partial bool TryGetCacheHit(JsonElement Usage, out i64 Value);

	[Doc("把事件體裡的 error 物件轉成接入失敗。")]
	private static partial LlmCallErr MkErrFromPayload(JsonElement Err);

	[Doc("拼圖片的 data URL。協議要的是含 MIME 的完整 data URL, 不是裸 Base64。")]
	private static partial str MkDataUrl(ImgIn Img);

	[Doc("解析工具的參數 Schema; 解析不了時當作呼叫方的程式缺陷。")]
	private static partial JsonDocument ParseSchema(ToolDef Def);

	[Doc("取非空字串屬性; 空串視同沒有, 免得把空增量當成一條片段發出去。")]
	private static partial bool TryGetNonEmptyString(JsonElement Obj, str Name, out str Value);

	[Doc("取整數屬性; 缺失或型別不符時回 false。")]
	private static partial bool TryGetInt64(JsonElement Obj, str Name, out i64 Value);

	[Doc("取字串屬性; 缺失或型別不符時回 null。")]
	private static partial str? ReadStr(JsonElement Obj, str Name);

	[Doc("文字裡是否帶內容政策的拒絕標記。")]
	private static partial bool ContainsContentFilter(str? Text);

	[Doc("把過長的響應體截斷, 避免一條錯誤訊息佔滿日誌。")]
	private static partial str Truncate(str Text, i32 Max);
}
