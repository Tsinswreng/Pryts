namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
本端的 JSON 書寫門面。

*為何不用 `JsonSerializer`*: 協議訊息的形狀幾乎都是「固定外殼 + 可選欄位」,
而 AOT 下反射式序列化不可用、源生成 context 又必須逐型別登記。
本專案的 {{nameof(Pryts.Core.Infra.Json.AppJsonCtx)}} 由 Core 的生成器獨佔登記清單,
Biz 這一層不該也不能往裡塞型別; 故協議這一側一律用 `Utf8JsonWriter` 手寫,
既不吃反射也不吃源生成, 還能把「id 原樣抄回」這類要求做準。

*為何回字串而不是直接寫流*: 一條訊息要先完整成形才能算長度、寫換行;
先成形再交給 {{nameof(AcpOut)}} 成批寫出, 邏輯也更好測。
""")]
public static partial class AcpJson {
	[Doc("""
	寫入器選項: 不縮排(一行一條訊息)、中文不轉義(與全應用其他 JSON 一致)。

	*為何 `SkipValidation = false`*: 本端自己寫的內容必須當場寫錯就炸,
	免得把壞 JSON 發到客戶端之後才由對方報錯。
	""")]
	static readonly System.Text.Json.JsonWriterOptions WriterOpt = new() {
		Indented = false,
		Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
		SkipValidation = false,
	};

	[Doc("""
	用寫入器回調生成一段 JSON 文字。

	#Prm[Fn][往寫入器裡寫內容的回調; 必須自己配平 begin/end]
	#Rtn[緊湊的 JSON 文字, 中文不轉義]
	#Eg[
		```cs
		var J = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString("a", 1);
			W.WriteEndObject();
		});
		```
	]
	""")]
	public static partial str Write(Action<System.Text.Json.Utf8JsonWriter> Fn);

	[Doc("""
	把已組好的 JSON 片段原樣塞進目前位置。

	*用在哪*: 方法處理器回傳的 result 是一段 JSON 物件文字, 要原樣當物件的值寫出去,
	不能再包一層字串轉義。跳過合法性校驗是因為那段文字本來就是本端用寫入器產生的。

	#Prm[Writer][目標寫入器]
	#Prm[Json][合法 JSON 文字]
	""")]
	public static partial void WriteRaw(System.Text.Json.Utf8JsonWriter Writer, str Json);

	[Doc("""
	判斷一段文字是不是合法 JSON。

	*用在哪*: 工具參數是模型給的原始字串, 可能是壞的;
	合法就當 JSON 放進 rawInput, 不合法就原樣當字串放, 兩種都算誠實投影。

	#Prm[Json][待判定的文字]
	#Rtn[是合法 JSON 為真]
	""")]
	public static partial bool IsValid(str Json);
}
