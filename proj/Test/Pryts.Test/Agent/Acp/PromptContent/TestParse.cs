namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片測 `{{nameof(AcpPromptContent.Parse)}}`。")]
public partial class TestAcpPromptContent {
	[Doc("掛上用例。")]
	public partial void RegisterParse();

	[Doc("文字、圖片、資源連結依序被收下, 文字按順序拼接。")]
	public partial Task<obj?> Parse_TextImageAndLink(obj? O);

	[Doc("音訊與內嵌資源明確拒絕, 不靜默忽略。")]
	public partial Task<obj?> Parse_RejectsUnsupportedBlocks(obj? O);

	[Doc("缺 prompt、不是陣列、未知型別都回失敗。")]
	public partial Task<obj?> Parse_RejectsBadInput(obj? O);

	[Doc("空陣列解析成功但沒有任何內容(由呼叫方判定為空提示)。")]
	public partial Task<obj?> Parse_EmptyArray(obj? O);
}
