namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core.Llm;
using Tsinswreng.CsCore;

[Doc("""
`session/prompt` 的內容塊解析結果。

*為何要一個專門的型別*: 提示內容是「有序的內容塊」, 而引擎要的是
「一段文字 + 一組圖片」。這個轉換有明確的邊界(哪些塊支援、哪些明確拒絕),
抽成純函數才能單獨測, 不必起整個伺服器。
""")]
public partial class AcpPromptContent {
	[Doc("合併後的文字; 沒有文字塊時為空字串。")]
	public str Text { get; set; } = "";
	[Doc("圖片; 依內容塊順序。")]
	public IList<ImgIn> Images { get; set; } = [];
	[Doc("解析失敗的原因; 成功時為 null。")]
	public str? ErrMsg { get; set; }

	[Doc("是否解析失敗。")]
	public bool IsErr => ErrMsg is not null;

	[Doc("""
	解析協議的 `prompt` 欄位。

	*支援的塊*: `text`(拼接)、`image`(交引擎當輸入圖片)、
	`resource_link`(以 `[resource_link name=… uri=…]` 形式併入文字, 這是協議規定的基線能力)。
	*明確拒絕的塊*: `audio`、`resource`(內嵌上下文), 以及任何未知型別——
	本端不假裝收下聽不懂的東西。

	#Prm[PromptArray][`session/prompt` 的 `prompt` 欄位; 缺失或不是陣列即失敗]
	#Rtn[解析結果; 失敗時 {{nameof(ErrMsg)}} 有值]
	""")]
	public static partial AcpPromptContent Parse(JsonElement? PromptArray);
}
