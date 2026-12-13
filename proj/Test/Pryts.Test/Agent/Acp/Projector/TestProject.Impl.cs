namespace Pryts.Test.Agent.Acp;

using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpEvProjector)}} 的投影分片實現。")]
public partial class TestAcpEvProjector {
	public partial void RegisterProject() {
		this.AddTestCase(nameof(ProjectDelta_TextChunksShareMessageId), ProjectDelta_TextChunksShareMessageId!);
		this.AddTestCase(nameof(ProjectDelta_StartChangesMessageId), ProjectDelta_StartChangesMessageId!);
		this.AddTestCase(nameof(ProjectDelta_ThinkingUsesThoughtChunk), ProjectDelta_ThinkingUsesThoughtChunk!);
		this.AddTestCase(nameof(ProjectDelta_EmptyTextSkipped), ProjectDelta_EmptyTextSkipped!);
		this.AddTestCase(nameof(ProjectEv_ToolCallShape), ProjectEv_ToolCallShape!);
		this.AddTestCase(nameof(ProjectEv_ToolCallBadArgsAsString), ProjectEv_ToolCallBadArgsAsString!);
		this.AddTestCase(nameof(ProjectEv_ToolResultFailed), ProjectEv_ToolResultFailed!);
		this.AddTestCase(nameof(ProjectEv_Usage), ProjectEv_Usage!);
		this.AddTestCase(nameof(ProjectEv_UsageWithoutInTokensSkipped), ProjectEv_UsageWithoutInTokensSkipped!);
		this.AddTestCase(nameof(ProjectEv_AssistantMsgNotProjected), ProjectEv_AssistantMsgNotProjected!);
		this.AddTestCase(nameof(ProjectEv_ToolCallWithoutIdSkipped), ProjectEv_ToolCallWithoutIdSkipped!);
	}

	[Doc("""
	建一個本輪投影器。

	#Rtn[會話 id 固定為 `s1`、上下文窗口 1000 的投影器]
	""")]
	static AcpEvProjector Mkr() {
		return new AcpEvProjector(
			new AcpServerCfg { ContextWindowTokens = 1000 }
			, "s1"
		);
	}

	[Doc("""
	把投影結果解析成 `JsonElement`; 呼叫方負責 Dispose 文件。

	#Prm[Update][update 物件 JSON]
	#Rtn[解析後的文件]
	""")]
	static JsonDocument Parse(str Update) {
		return JsonDocument.Parse(Update);
	}

	public partial Task<obj?> ProjectDelta_TextChunksShareMessageId(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		// 1: 開始一條回覆, 再給兩段文字。
		T(Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.AssistantStart, SessId = "s1" }).Count == 0, "the start itself produces no update");
		var First = Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "Hel", SessId = "s1" });
		var Second = Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "lo", SessId = "s1" });
		T(First.Count == 1 && Second.Count == 1, "each text delta projects one update");

		// 2: 兩條的 messageId 必須相同, 內容各自是自己的片段。
		using var A = Parse(First[0]);
		using var B = Parse(Second[0]);
		T(A.RootElement.GetProperty(AcpWire.SessionUpdateKind).GetString() == AcpUpdateKinds.AgentMessageChunk, "the update kind is agent_message_chunk");
		T(
			A.RootElement.GetProperty(AcpWire.MessageId).GetString()
			== B.RootElement.GetProperty(AcpWire.MessageId).GetString()
			, "chunks of one message share the message id"
		);
		T(A.RootElement.GetProperty(AcpWire.Content).GetProperty(AcpWire.Text).GetString() == "Hel", "the first chunk carries its own text");
		T(B.RootElement.GetProperty(AcpWire.Content).GetProperty(AcpWire.Text).GetString() == "lo", "the second chunk carries its own text");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectDelta_StartChangesMessageId(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		// 1: 第一條回覆。
		Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.AssistantStart, SessId = "s1" });
		using var A = Parse(Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "a" })[0]);
		// 2: 第二條回覆; messageId 必須變, 否則客戶端會把兩條回覆接在同一條。
		Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.AssistantStart, SessId = "s1" });
		using var B = Parse(Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "b" })[0]);
		T(
			A.RootElement.GetProperty(AcpWire.MessageId).GetString()
			!= B.RootElement.GetProperty(AcpWire.MessageId).GetString()
			, "a new assistant reply must get a new message id"
		);
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectDelta_ThinkingUsesThoughtChunk(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		var Updates = Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Thinking, Text = "hmm", SessId = "s1" });
		T(Updates.Count == 1, "thinking projects one update");
		using var Doc = Parse(Updates[0]);
		T(
			Doc.RootElement.GetProperty(AcpWire.SessionUpdateKind).GetString() == AcpUpdateKinds.AgentThoughtChunk
			, "thinking must not be mixed into the message body"
		);
		T(Doc.RootElement.GetProperty(AcpWire.Content).GetProperty(AcpWire.Text).GetString() == "hmm", "the thinking text is carried");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectDelta_EmptyTextSkipped(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		// 1: 空增量與 null 增量都不該上協議。
		T(Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = "" }).Count == 0, "empty text is skipped");
		T(Projector.ProjectDelta(new AgentDelta { Kind = EAgentDeltaKind.Text, Text = null }).Count == 0, "null text is skipped");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_ToolCallShape(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		var Updates = Projector.ProjectEv(new SessEv {
			Type = ESessEvType.ToolCall,
			ToolCallId = "c1",
			ToolName = "read_file",
			ArgsJson = """{"path":"a.txt"}""",
		});
		T(Updates.Count == 1, "one tool call projects one update");

		// 1: 協議要求的欄位都要在: id、標題、分類、狀態、原始輸入。
		using var Doc = Parse(Updates[0]);
		var Root = Doc.RootElement;
		T(Root.GetProperty(AcpWire.SessionUpdateKind).GetString() == AcpUpdateKinds.ToolCall, "the update kind is tool_call");
		T(Root.GetProperty(AcpWire.ToolCallId).GetString() == "c1", "the tool call id is carried");
		T(Root.GetProperty(AcpWire.Title).GetString() == "read_file", "the title is the tool name");
		T(Root.GetProperty(AcpWire.Kind).GetString() == "read", "read_file maps to the read kind");
		T(Root.GetProperty(AcpWire.Status).GetString() == AcpUpdateKinds.StatusInProgress, "a fresh call is in progress");

		// 2: 參數以 JSON 原樣放進 rawInput, 同時給一份文字內容。
		T(Root.GetProperty(AcpWire.RawInput).GetProperty("path").GetString() == "a.txt", "rawInput keeps the argument structure");
		var Content = Root.GetProperty(AcpWire.Content);
		T(Content.GetArrayLength() == 1, "one content entry");
		T(
			Content[0].GetProperty(AcpWire.ContentType).GetString() == AcpUpdateKinds.ContentWrapper
			, "the tool content is wrapped as type=content"
		);
		T(
			Content[0].GetProperty(AcpWire.Content).GetProperty(AcpWire.Text).GetString() == """{"path":"a.txt"}"""
			, "the arguments are visible as text too"
		);
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_ToolCallBadArgsAsString(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		var Updates = Projector.ProjectEv(new SessEv {
			Type = ESessEvType.ToolCall,
			ToolCallId = "c1",
			ToolName = "unknown_tool",
			ArgsJson = "{not json",
		});
		using var Doc = Parse(Updates[0]);
		var Root = Doc.RootElement;
		// 1: 模型給的壞參數不修補, 原樣當字串放; 認不出來的工具名歸 other。
		T(Root.GetProperty(AcpWire.RawInput).ValueKind == JsonValueKind.String, "invalid argument JSON is kept as a string");
		T(Root.GetProperty(AcpWire.RawInput).GetString() == "{not json", "the broken text is preserved verbatim");
		T(Root.GetProperty(AcpWire.Kind).GetString() == "other", "an unknown tool is classified as other");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_ToolResultFailed(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		var Updates = Projector.ProjectEv(new SessEv {
			Type = ESessEvType.ToolResult,
			ToolCallId = "c1",
			Result = "boom",
			IsError = true,
		});
		using var Doc = Parse(Updates[0]);
		var Root = Doc.RootElement;
		T(Root.GetProperty(AcpWire.SessionUpdateKind).GetString() == AcpUpdateKinds.ToolCallUpdate, "tool results are tool_call_update");
		T(Root.GetProperty(AcpWire.Status).GetString() == AcpUpdateKinds.StatusFailed, "a failed result reports status=failed");
		T(
			Root.GetProperty(AcpWire.Content)[0].GetProperty(AcpWire.Content).GetProperty(AcpWire.Text).GetString() == "boom"
			, "the failure text is carried"
		);
		T(Root.GetProperty(AcpWire.RawOutput).GetString() == "boom", "the raw output is carried too");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_Usage(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		var Updates = Projector.ProjectEv(new SessEv { Type = ESessEvType.Usage, InTokens = 321, OutTokens = 12 });
		T(Updates.Count == 1, "usage projects one update");
		using var Doc = Parse(Updates[0]);
		var Root = Doc.RootElement;
		T(Root.GetProperty(AcpWire.SessionUpdateKind).GetString() == AcpUpdateKinds.UsageUpdate, "the update kind is usage_update");
		T(Root.GetProperty(AcpWire.Used).GetInt64() == 321, "used is the input token count");
		T(Root.GetProperty(AcpWire.Size).GetInt64() == 1000, "size is the configured context window");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_UsageWithoutInTokensSkipped(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		// 1: 沒有「已用」就湊不出有意義的用量, 不上協議。
		T(Projector.ProjectEv(new SessEv { Type = ESessEvType.Usage, OutTokens = 5 }).Count == 0, "usage without input tokens is skipped");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_AssistantMsgNotProjected(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		// 1: 正文已經由增量即時送出; 提交事件再送一次會讓客戶端看到重複文字。
		T(
			Projector.ProjectEv(new SessEv { Type = ESessEvType.AssistantMsg, Text = "hello", Thinking = "hmm" }).Count == 0
			, "a committed assistant message is not projected again"
		);
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ProjectEv_ToolCallWithoutIdSkipped(obj? O) {
		var T = Assert.IsTrue;
		var Projector = Mkr();
		// 1: 沒有調用 id 就無法在客戶端建出可更新的工具卡; 寧可不上協議。
		T(Projector.ProjectEv(new SessEv { Type = ESessEvType.ToolCall, ToolName = "x" }).Count == 0, "a tool call without an id is skipped");
		return Task.FromResult<obj?>(NIL);
	}
}
