namespace Pryts.Biz.Agent.Acp;

using System.Text;
using System.Text.Json;
using Pryts.Core.Llm;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpPromptContent)}} 的實現。")]
public partial class AcpPromptContent {
	public static partial AcpPromptContent Parse(JsonElement? PromptArray) {
		// 1: 沒有 prompt 或不是陣列, 都是客戶端把請求寫錯了。
		if (PromptArray is not { ValueKind: JsonValueKind.Array } Blocks) {
			return Fail("The \"prompt\" member must be an array of content blocks.");
		}
		var Text = new StringBuilder();
		var Images = new List<ImgIn>();

		foreach (var Block in Blocks.EnumerateArray()) {
			// 2: 每個塊都必須是帶 type 的物件。
			if (Block.ValueKind != JsonValueKind.Object
				|| !Block.TryGetProperty(AcpWire.ContentType, out var TypeEl)
				|| TypeEl.ValueKind != JsonValueKind.String) {
				return Fail("Each content block must be an object with a string \"type\" member.");
			}
			var Type = TypeEl.GetString() ?? "";
			switch (Type) {
				// 3: 文字: 直接拼接。客戶端常把同一句話拆成多塊, 逐塊之間不該插入分隔符。
				case AcpUpdateKinds.TextBlock: {
					if (!Block.TryGetProperty(AcpWire.Text, out var TextEl)
						|| TextEl.ValueKind != JsonValueKind.String) {
						return Fail("A text content block must carry a string \"text\" member.");
					}
					Text.Append(TextEl.GetString());
					break;
				}
				// 4: 圖片: 直接轉成引擎的輸入圖片; uri 是給人看的, 引擎用不到。
				case "image": {
					if (!Block.TryGetProperty(AcpWire.BlobData, out var DataEl)
						|| DataEl.ValueKind != JsonValueKind.String
						|| !Block.TryGetProperty(AcpWire.MimeType, out var MimeEl)
						|| MimeEl.ValueKind != JsonValueKind.String) {
						return Fail("An image content block must carry string \"data\" and \"mimeType\" members.");
					}
					Images.Add(new ImgIn {
						MediaType = MimeEl.GetString() ?? "",
						Base64 = DataEl.GetString() ?? "",
					});
					break;
				}
				// 5: 資源連結: 協議的基線能力; 併成文字引用, 模型可以用自己的工具打開它。
				case "resource_link": {
					if (!Block.TryGetProperty(AcpWire.Name, out var NameEl)
						|| NameEl.ValueKind != JsonValueKind.String
						|| !Block.TryGetProperty(AcpWire.Uri, out var UriEl)
						|| UriEl.ValueKind != JsonValueKind.String) {
						return Fail("A resource_link content block must carry string \"name\" and \"uri\" members.");
					}
					Text.Append("[resource_link name=")
						.Append(NameEl.GetString())
						.Append(" uri=")
						.Append(UriEl.GetString())
						.Append(']');
					break;
				}
				// 6: 聽不懂或聽得懂但做不到的塊, 一律明確拒絕, 不靜默丟棄。
				case "audio":
					return Fail("Audio content blocks are not supported by this agent.");
				case "resource":
					return Fail("Embedded resource content blocks are not supported; send text or a resource_link instead.");
				default:
					return Fail($"Unsupported content block type \"{Type}\".");
			}
		}

		// 7: 全部解析完; 空提示由呼叫方判斷(它知道引擎要什麼)。
		return new AcpPromptContent { Text = Text.ToString(), Images = Images };
	}

	[Doc("""
	造一個失敗結果。

	#Prm[Msg][原因]
	#Rtn[失敗結果]
	""")]
	static AcpPromptContent Fail(str Msg) {
		return new AcpPromptContent { ErrMsg = Msg };
	}
}
