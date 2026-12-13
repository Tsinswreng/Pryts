namespace Pryts.Test.Agent.Acp;

using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpPromptContent)}} 的實現。")]
public partial class TestAcpPromptContent {
	public partial void RegisterParse() {
		this.AddTestCase(nameof(Parse_TextImageAndLink), Parse_TextImageAndLink!);
		this.AddTestCase(nameof(Parse_RejectsUnsupportedBlocks), Parse_RejectsUnsupportedBlocks!);
		this.AddTestCase(nameof(Parse_RejectsBadInput), Parse_RejectsBadInput!);
		this.AddTestCase(nameof(Parse_EmptyArray), Parse_EmptyArray!);
	}

	public partial Task<obj?> Parse_TextImageAndLink(obj? O) {
		var T = Assert.IsTrue;
		// 1: 一份混合提示: 文字、圖片、資源連結再一段文字。
		using var Doc = JsonDocument.Parse("""
			[
				{"type":"text","text":"please look at "},
				{"type":"image","data":"aGk=","mimeType":"image/png"},
				{"type":"resource_link","name":"spec","uri":"file:///spec.md"},
				{"type":"text","text":" and summarize"}
			]
			""");
		var Parsed = AcpPromptContent.Parse(Doc.RootElement);

		// 2: 文字按出現順序拼接; 資源連結以協議規定的引用形式併進文字。
		T(!Parsed.IsErr, $"expected success, got {Parsed.ErrMsg}");
		T(
			Parsed.Text == "please look at [resource_link name=spec uri=file:///spec.md] and summarize"
			, $"unexpected text: {Parsed.Text}"
		);
		// 3: 圖片原樣轉成引擎的輸入圖片。
		T(Parsed.Images.Count == 1, "one image block yields one input image");
		T(Parsed.Images[0].Base64 == "aGk=", "the base64 payload is preserved");
		T(Parsed.Images[0].MediaType == "image/png", "the media type is preserved");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_RejectsUnsupportedBlocks(obj? O) {
		var T = Assert.IsTrue;
		// 1: 音訊塊: 本端不公布 audio 能力, 收到就要明確拒絕。
		using var Audio = JsonDocument.Parse("""[{"type":"audio","data":"x","mimeType":"audio/wav"}]""");
		T(AcpPromptContent.Parse(Audio.RootElement).IsErr, "audio blocks are rejected");
		// 2: 內嵌資源: 本端沒有 embeddedContext 能力。
		using var Resource = JsonDocument.Parse("""[{"type":"resource","resource":{"uri":"file:///a"}}]""");
		T(AcpPromptContent.Parse(Resource.RootElement).IsErr, "embedded resource blocks are rejected");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_RejectsBadInput(obj? O) {
		var T = Assert.IsTrue;
		// 1: 沒有 prompt、不是陣列都是客戶端寫錯。
		T(AcpPromptContent.Parse(null).IsErr, "a missing prompt is rejected");
		using var NotArray = JsonDocument.Parse("""{"type":"text","text":"x"}""");
		T(AcpPromptContent.Parse(NotArray.RootElement).IsErr, "a non-array prompt is rejected");
		// 2: 未知型別與缺欄位也拒絕, 不猜。
		using var Unknown = JsonDocument.Parse("""[{"type":"hologram"}]""");
		T(AcpPromptContent.Parse(Unknown.RootElement).IsErr, "unknown block types are rejected");
		using var NoText = JsonDocument.Parse("""[{"type":"text"}]""");
		T(AcpPromptContent.Parse(NoText.RootElement).IsErr, "a text block without text is rejected");
		using var NoData = JsonDocument.Parse("""[{"type":"image","mimeType":"image/png"}]""");
		T(AcpPromptContent.Parse(NoData.RootElement).IsErr, "an image block without data is rejected");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Parse_EmptyArray(obj? O) {
		var T = Assert.IsTrue;
		// 1: 空陣列本身合法(解析成功), 但沒有內容; 「空提示」的判定留給呼叫方。
		using var Doc = JsonDocument.Parse("[]");
		var Parsed = AcpPromptContent.Parse(Doc.RootElement);
		T(!Parsed.IsErr, "an empty array parses");
		T(Parsed.Text.Length == 0 && Parsed.Images.Count == 0, "nothing was collected");
		return Task.FromResult<obj?>(NIL);
	}
}
