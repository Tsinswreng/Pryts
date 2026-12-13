namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片測 `{{nameof(AcpEvProjector)}}` 的兩個公開投影函數。")]
public partial class TestAcpEvProjector {
	[Doc("掛上用例。")]
	public partial void RegisterProject();

	[Doc("同一條回覆的兩個文字增量共用一個 messageId。")]
	public partial Task<obj?> ProjectDelta_TextChunksShareMessageId(obj? O);

	[Doc("新的 AssistantStart 換一個 messageId。")]
	public partial Task<obj?> ProjectDelta_StartChangesMessageId(obj? O);

	[Doc("思考增量走 agent_thought_chunk, 不混進正文。")]
	public partial Task<obj?> ProjectDelta_ThinkingUsesThoughtChunk(obj? O);

	[Doc("空文字增量不產生更新。")]
	public partial Task<obj?> ProjectDelta_EmptyTextSkipped(obj? O);

	[Doc("工具調用投影出 title、kind、status、rawInput 與 content。")]
	public partial Task<obj?> ProjectEv_ToolCallShape(obj? O);

	[Doc("壞掉的工具參數原樣當字串放進 rawInput。")]
	public partial Task<obj?> ProjectEv_ToolCallBadArgsAsString(obj? O);

	[Doc("失敗的工具結果投影成 status=failed。")]
	public partial Task<obj?> ProjectEv_ToolResultFailed(obj? O);

	[Doc("用量事件投影成 usage_update, used 取輸入 token 數。")]
	public partial Task<obj?> ProjectEv_Usage(obj? O);

	[Doc("沒有輸入 token 的用量事件不投影。")]
	public partial Task<obj?> ProjectEv_UsageWithoutInTokensSkipped(obj? O);

	[Doc("已提交的助手消息不再投影, 否則客戶端會看到重複文字。")]
	public partial Task<obj?> ProjectEv_AssistantMsgNotProjected(obj? O);

	[Doc("沒有調用 id 的工具事件不投影。")]
	public partial Task<obj?> ProjectEv_ToolCallWithoutIdSkipped(obj? O);
}
