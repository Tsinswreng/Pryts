namespace Pryts.Biz.Agent.Prompt;

using System.Text;
using Pryts.Core;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

// 實現文件：只放 SessEvProjector 兩個成員的實現，聲明見 SessEvProjector.cs。

public static partial class SessEvProjector {
	[Doc($$"""
	摘要訊息的前綴。

	*為何要一句明確的標記*: 模型要能分辨「這是被壓縮過的背景」而不是用戶剛說的話;
	人看日誌時也一眼看得出歷史從哪裡被切斷。
	""")]
	public static str SummaryPrefix => "【上下文已壓縮】以下是先前對話的摘要，作為後續工作的背景：\n";

	public static partial async Task<IList<LlmMsg>> Project(
		IList<SessEv> Evs, ISessionStore Store, str SessId, CT Ct
	) {
		var R = new List<LlmMsg>();
		// 記住最近一條 Assistant 訊息：其後的 ToolCall 事件都掛到它身上。
		LlmMsg? LastAssistant = null;

		foreach (var Ev in Evs) {
			Ct.ThrowIfCancellationRequested();
			switch (Ev.Type) {
				case ESessEvType.Compact:
					// 壓縮事件是新的起點：先前歷史整體被摘要取代，這條事件之前的訊息不再送出。
					R.Clear();
					R.Add(new LlmMsg {
						Role = EMsgRole.User,
						Text = SummaryPrefix + (Ev.Text ?? ""),
					});
					LastAssistant = null;
					break;

				case ESessEvType.UserMsg: {
					var M = new LlmMsg {
						Role = EMsgRole.User,
						Text = Ev.Text,
					};
					if (Ev.Attachments is { Count: > 0 }) {
						// 圖片不在事件裡，按引用讀回；讀不到就讓投影失敗，不靜默丟圖。
						var Imgs = new List<ImgIn>(Ev.Attachments.Count);
						foreach (var Ref in Ev.Attachments) {
							Imgs.Add(await Store.ReadAttachment(SessId, Ref, Ct));
						}
						M.Images = Imgs;
					}
					R.Add(M);
					LastAssistant = null;
					break;
				}

				case ESessEvType.AssistantMsg: {
					var M = new LlmMsg {
						Role = EMsgRole.Assistant,
						Text = Ev.Text,
						Thinking = Ev.Thinking,
						// 先給空清單：有些供應商要求 assistant 訊息一定帶 tool_calls 欄位，
						// 沒有調用時是空陣列而不是缺欄位。
						ToolCalls = [],
					};
					R.Add(M);
					LastAssistant = M;
					break;
				}

				case ESessEvType.ToolCall:
					if (LastAssistant is null) {
						// 找不到歸屬的調用不進歷史：它沒有對應的 assistant 訊息，
						// 送給供應商會變成不合法的訊息序列。留一條警告便於追日誌損壞。
						AppLog.Warn($"會話 '{SessId}' 有一條沒有歸屬的 ToolCall 事件，投影時略過。");
						break;
					}
					(LastAssistant.ToolCalls ??= []).Add(new ToolCall {
						Id = Ev.ToolCallId ?? "",
						Name = Ev.ToolName ?? "",
						ArgsJson = Ev.ArgsJson ?? "{}",
					});
					break;

				case ESessEvType.ToolResult:
					R.Add(new LlmMsg {
						Role = EMsgRole.Tool,
						ToolCallId = Ev.ToolCallId,
						ToolName = Ev.ToolName,
						ToolContent = Ev.Result,
						IsToolError = Ev.IsError,
					});
					// 不重置 LastAssistant：同一個 assistant 可以有多個工具調用，
					// 它們的 ToolResult 之間還可能夾著別的 ToolCall。
					break;

				case ESessEvType.SystemPrompt:
					// 系統提示每輪由 BuildSystem 重新組出來, 不是歷史的一部分;
					// 若把它投影成訊息, 模型會看到兩份系統提示(而且可能互相矛盾)。
					break;

				default:
					// TurnStart／TurnEnd／Usage／Err／CfgChange／SessMeta／Subagent
					// 都不是模型可見內容；Err 裡的中斷正文因此不會被送回模型。
					break;
			}
		}
		return R;
	}

	public static partial str RenderForSummary(IList<LlmMsg> Msgs, i32 MaxChars) {
		var Sb = new StringBuilder();
		foreach (var M in Msgs) {
			AppendMsg(Sb, M);
		}
		var Text = Sb.ToString();
		if (Text.Length <= MaxChars) {
			return Text;
		}

		// 超出上限時保留開頭與結尾，只砍中段。
		// *為何不能只留結尾*: 投影後的第一條訊息是上一次的摘要，那是更早歷史的唯一記錄，
		// 只留結尾會把它砍掉，於是每次壓縮都丟掉先前摘要裡的事實。
		var Head = MaxChars / 3;
		var Tail = MaxChars - Head;
		return string.Concat(
			SafeHead(Text, Head)
			,"\n…（中段因長度限制省略）…\n"
			,SafeTail(Text, Tail)
		);
	}

	public static partial str SafeHead(str S, i32 Len){
		if (Len <= 0 || str.IsNullOrEmpty(S)) {
			return "";
		}
		if (Len >= S.Length) {
			return S;
		}
		// 切點剛好落在代理對中間時退一格, 否則頭尾各留半個代理對, 兩邊都是無效字元。
		if (char.IsHighSurrogate(S[Len - 1])) {
			Len--;
		}
		return S[..Len];
	}

	public static partial str SafeTail(str S, i32 Len){
		if (Len <= 0 || str.IsNullOrEmpty(S)) {
			return "";
		}
		if (Len >= S.Length) {
			return S;
		}
		var Start = S.Length - Len;
		if (char.IsLowSurrogate(S[Start])) {
			Start++;
		}
		return S[Start..];
	}

	[Doc("把一條訊息按角色渲染成文字段落。")]
	static void AppendMsg(StringBuilder Sb, LlmMsg M) {
		switch (M.Role) {
			case EMsgRole.User:
				Sb.Append("[用戶] ").AppendLine(M.Text ?? "");
				if (M.Images is { Count: > 0 }) {
					Sb.Append("[圖片] ").Append(M.Images.Count).AppendLine(" 張（摘要不含圖片內容）");
				}
				break;

			case EMsgRole.Assistant:
				Sb.Append("[助手] ").AppendLine(M.Text ?? "");
				if (M.ToolCalls is { Count: > 0 }) {
					foreach (var C in M.ToolCalls) {
						Sb.Append("[工具調用] ").Append(C.Name).Append('(').Append(C.ArgsJson).AppendLine(")");
					}
				}
				break;

			case EMsgRole.Tool:
				Sb.Append("[工具結果] ").Append(M.ToolName ?? "").Append(' ').AppendLine(M.ToolContent ?? "");
				break;

			case EMsgRole.System:
				Sb.Append("[系統] ").AppendLine(M.Text ?? "");
				break;

			default:
				Sb.AppendLine(M.Text ?? "");
				break;
		}
	}
}
