namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
`session/update` 通知裡的判別值, 以及工具狀態的取值。

*為何集中*: 這些字串是客戶端用來分辨更新種類的唯一依據, 拼錯一個字母
客戶端就會把整條更新當成未知型別丟掉, 而且不會有任何錯誤提示。
""")]
public static class AcpUpdateKinds {
	[Doc("助手正文增量。")]
	public const str AgentMessageChunk = "agent_message_chunk";
	[Doc("助手思考增量。")]
	public const str AgentThoughtChunk = "agent_thought_chunk";
	[Doc("工具調用開始。")]
	public const str ToolCall = "tool_call";
	[Doc("工具調用狀態或結果的更新。")]
	public const str ToolCallUpdate = "tool_call_update";
	[Doc("上下文用量。")]
	public const str UsageUpdate = "usage_update";

	[Doc("工具內容的外層包裝型別; 協議只有這一種再加上 diff。")]
	public const str ContentWrapper = "content";
	[Doc("內容塊型別: 純文字。")]
	public const str TextBlock = "text";

	[Doc("工具正在執行。")]
	public const str StatusInProgress = "in_progress";
	[Doc("工具成功完成。")]
	public const str StatusCompleted = "completed";
	[Doc("工具失敗。")]
	public const str StatusFailed = "failed";
}
