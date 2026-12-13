namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpEvProjector)}} 的實現。")]
public partial class AcpEvProjector {
	public partial AcpEvProjector(AcpServerCfg Cfg, str SessId) {
		// 1: 兩個依賴都必須有; 沒有設定就沒有窗口大小, 沒有會話 id 就無處可送。
		this.Cfg = Cfg ?? throw new ArgumentNullException(nameof(Cfg));
		this.SessId = SessId;
	}

	public partial IList<str> ProjectDelta(AgentDelta Delta) {
		// 1: 助手回覆開始: 換一個消息 id, 本身不產生更新。
		if (Delta.Kind == EAgentDeltaKind.AssistantStart) {
			BeginMessage();
			return [];
		}
		// 2: 回覆結束: 不產生更新; 這一輪的收尾由 prompt 回應表達。
		if (Delta.Kind == EAgentDeltaKind.AssistantEnd) {
			return [];
		}
		// 3: 文字與思考: 空增量不上協議(客戶端不需要知道「這裡有一個空字串」)。
		var Text = Delta.Text;
		if (string.IsNullOrEmpty(Text)) {
			return [];
		}
		// 3.1: 引擎沒發 AssistantStart 就直接給增量時, 這裡補一個消息 id,
		//      否則所有增量都會掛在序號 0 上, 客戶端會把它們當成不同消息。
		if (_MsgSeq == 0) {
			BeginMessage();
		}
		// 4: 兩種增量各自對應一個標準更新種類。
		var Kind = Delta.Kind == EAgentDeltaKind.Thinking
			? AcpUpdateKinds.AgentThoughtChunk
			: AcpUpdateKinds.AgentMessageChunk;
		return [Chunk(Kind, Text!)];
	}

	public partial IList<str> ProjectEv(SessEv Ev) {
		// 1: 只投影「有標準對應」的已提交事實; 其餘事件(輪次開始/結束、配置變更、
		//    子智能體、錯誤)在 ACP 裡沒有對應的更新, 硬塞會變成自創協議。
		return Ev.Type switch {
			ESessEvType.ToolCall => ProjectToolCall(Ev),
			ESessEvType.ToolResult => ProjectToolResult(Ev),
			ESessEvType.Usage => ProjectUsage(Ev),
			_ => [],
		};
	}

	partial void BeginMessage() {
		// 1: 單調加一; 本輪內唯一即可, 不必是全域唯一 id。
		_MsgSeq++;
	}

	private partial str CurMessageId() {
		// 1: 前綴會話 id 讓不同會話的消息 id 不會撞在一起。
		return $"{SessId}:{_MsgSeq}";
	}

	private partial str Chunk(str UpdateKind, str Text) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionUpdateKind, UpdateKind);
			W.WriteString(AcpWire.MessageId, CurMessageId());
			// 內容塊: 型別 + 文字; 思考與正文用同一種塊, 靠 UpdateKind 區分。
			W.WriteStartObject(AcpWire.Content);
			W.WriteString(AcpWire.ContentType, AcpUpdateKinds.TextBlock);
			W.WriteString(AcpWire.Text, Text);
			W.WriteEndObject();
			W.WriteEndObject();
		});
	}

	private partial IList<str> ProjectToolCall(SessEv Ev) {
		// 1: 沒有調用 id 就無法在協議裡建出可更新的工具卡; 這種事件不上協議。
		var CallId = Ev.ToolCallId;
		if (string.IsNullOrWhiteSpace(CallId)) {
			return [];
		}
		var ToolName = Ev.ToolName ?? "";
		var Kind = AcpToolKinds.FromToolName(ToolName);
		var Args = Ev.ArgsJson ?? "";

		var Update = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionUpdateKind, AcpUpdateKinds.ToolCall);
			W.WriteString(AcpWire.ToolCallId, CallId);
			// 標題必須是人能讀的; 工具名本身就是最準確的描述, 空的話給一個中性字樣。
			W.WriteString(AcpWire.Title, ToolName.Length > 0 ? ToolName : AcpTexts.UnnamedTool);
			W.WriteString(AcpWire.Kind, AcpToolKinds.ToWire(Kind));
			W.WriteString(AcpWire.Status, AcpUpdateKinds.StatusInProgress);

			// 2: 參數原樣放進 rawInput: 合法 JSON 就當 JSON, 壞字串就當字串, 不擅自修補。
			if (Args.Length > 0) {
				W.WritePropertyName(AcpWire.RawInput);
				if (AcpJson.IsValid(Args)) {
					AcpJson.WriteRaw(W, Args);
				} else {
					W.WriteStringValue(Args);
				}
				// 3: 同時給一份文字內容, 讓只渲染 content 的客戶端也看得到調用參數。
				W.WriteStartArray(AcpWire.Content);
				WriteTextContent(W, Args);
				W.WriteEndArray();
			}
			W.WriteEndObject();
		});
		return [Update];
	}

	private partial IList<str> ProjectToolResult(SessEv Ev) {
		// 1: 沒有調用 id 就對不上任何工具卡, 不上協議。
		var CallId = Ev.ToolCallId;
		if (string.IsNullOrWhiteSpace(CallId)) {
			return [];
		}
		var Result = Ev.Result ?? "";
		var Failed = Ev.IsError == true;

		var Update = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionUpdateKind, AcpUpdateKinds.ToolCallUpdate);
			W.WriteString(AcpWire.ToolCallId, CallId);
			W.WriteString(
				AcpWire.Status
				, Failed ? AcpUpdateKinds.StatusFailed : AcpUpdateKinds.StatusCompleted
			);
			// 2: 結果正文一律以文字內容呈現; 協議的工具內容只有 content 與 diff 兩種。
			W.WriteStartArray(AcpWire.Content);
			WriteTextContent(W, Result);
			W.WriteEndArray();
			// 3: 另附原始輸出, 客戶端要做自己的呈現時不必再拼字串。
			if (Result.Length > 0) {
				W.WriteString(AcpWire.RawOutput, Result);
			}
			W.WriteEndObject();
		});
		return [Update];
	}

	private partial IList<str> ProjectUsage(SessEv Ev) {
		// 1: 協議的用量更新必須同時有「已用」與「窗口大小」; 缺一個就無意義。
		if (Ev.InTokens is not { } InTokens || Cfg.ContextWindowTokens <= 0) {
			return [];
		}
		// 2: 已用取輸入 token 數: 那是這一輪送進模型、實際佔住上下文的量。
		//    輸出 token 協議沒有對應欄位, 故不投影。
		var Update = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionUpdateKind, AcpUpdateKinds.UsageUpdate);
			W.WriteNumber(AcpWire.Used, InTokens);
			W.WriteNumber(AcpWire.Size, Cfg.ContextWindowTokens);
			W.WriteEndObject();
		});
		return [Update];
	}

	[Doc("""
	在目前位置寫一個「文字內容」的工具內容塊。

	#Prm[W][目標寫入器]
	#Prm[Text][文字]
	""")]
	private static partial void WriteTextContent(Utf8JsonWriter W, str Text) {
		// 1: 外層是工具內容的包裝 type=content, 內層才是標準的 ContentBlock。
		W.WriteStartObject();
		W.WriteString(AcpWire.ContentType, AcpUpdateKinds.ContentWrapper);
		W.WriteStartObject(AcpWire.Content);
		W.WriteString(AcpWire.ContentType, AcpUpdateKinds.TextBlock);
		W.WriteString(AcpWire.Text, Text);
		W.WriteEndObject();
		W.WriteEndObject();
	}
}
