namespace Pryts.Ui.Views.Chat;

using System.Text.Json;
using Avalonia.Media;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

// 實現文件：只放各項目 Vm 的建構子、計算屬性與行為，聲明見 VmChatItem.cs。

public partial class VmChatUserItem {
	public partial VmChatUserItem() {
		Kind = EChatItemKind.User;
	}

	public partial void BeginEdit() {
		EditText = Text;
		IsEditing = true;
	}

	public partial void CancelEdit() {
		IsEditing = false;
	}

	public partial bool HasImages {
		get {
			return ImageCount > 0;
		}
	}

	public partial str ImageNote {
		get {
			return ImageCount > 0 ? Todo.I18n($"圖片 {ImageCount} 張") : "";
		}
	}

	public partial str DisplayText {
		get {
			return str.IsNullOrWhiteSpace(Text)
				? Todo.I18n("（僅圖片）")
				: Text;
		}
	}

	public partial str WrappedText {
		get {
			return Display.BreakLongRuns(DisplayText);
		}
	}
}

public partial class VmChatAssistantItem {
	public partial VmChatAssistantItem() {
		Kind = EChatItemKind.Assistant;
	}

	public partial str StreamingMark {
		get {
			return IsStreaming ? "▍" : "";
		}
	}

	public partial bool HasThinking {
		get {
			return !str.IsNullOrWhiteSpace(Thinking);
		}
	}

	public partial str DisplayText {
		get {
			return Text.Length == 0 && IsStreaming
				? "…"
				: Text;
		}
	}

	public partial str WrappedText {
		get {
			return Display.BreakLongRuns(DisplayText);
		}
	}

	[Doc("是否有正文；空字串或空白都算沒有。")]
	public partial bool HasBody {
		get {
			return !str.IsNullOrWhiteSpace(WrappedText);
		}
	}

	public partial str ThinkingHeader {
		get {
			// DSH 的思考列: 圖標 + Think + 2px 分隔點 + 第一行預覽。
			// 箭頭另由 ThinkingChevron 控制並固定在列尾；預覽不再手動截斷，
			// 由 TextBlock 依實際可用寬度省略，避免右側白白空着。
			var Title = Todo.I18n("✦ 思考");
			var Line = FirstLineOfThinking();
			if (!ThinkingExpanded && Line.Length > 0) {
				return $"{Title}  ·  {Line}";
			}
			if (!ThinkingExpanded && IsStreaming) {
				return $"{Title}  ·  {Todo.I18n("進行中…")}";
			}
			return Title;
		}
	}

	public partial str ThinkingChevron {
		get {
			return ThinkingExpanded ? "▾" : "▸";
		}
	}

	[Doc("思考內容的第一行；收起時放在標題旁預覽，由控件按可用寬度省略。")]
	private str FirstLineOfThinking() {
		var T = Thinking;
		if (str.IsNullOrWhiteSpace(T)) {
			return "";
		}
		var Nl = T.IndexOf('\n');
		var Line = (Nl < 0 ? T : T[..Nl]).Trim();
		// 思考正文可能有 Markdown 粗體記號；預覽不需要這些符號，與 dsh 一致地清掉。
		return Line.Replace("**", "", StringComparison.Ordinal);
	}

	public partial bool ShowThinkingBody {
		get {
			return HasThinking && ThinkingExpanded;
		}
	}

	public partial void ToggleThinking() {
		ThinkingExpanded = !ThinkingExpanded;
	}

	public partial void AppendText(str Delta) {
		if (str.IsNullOrEmpty(Delta)) {
			return;
		}
		// 逐段追加而不是每次整串重設：TextBlock 只需要重排尾部，長回覆才不會每來一個片段就重排全文。
		Text += Delta;
	}

	public partial void AppendThinking(str Delta) {
		if (str.IsNullOrEmpty(Delta)) {
			return;
		}
		Thinking += Delta;
	}

	public partial void MarkStreamEnded() {
		IsStreaming = false;
		// 空回覆不在氣泡裡塞佔位字：由 Vm 改成一條灰色提示行，
		// 否則會留下一顆看起來像灰色錯誤框的空氣泡。
	}
}

public partial class VmChatToolItem {
	public partial VmChatToolItem() {
		Kind = EChatItemKind.Tool;
	}

	public partial str ArgsDisplay {
		get {
			return Display.Truncate(ArgsJson, ChatStyles.ArgsPreviewMaxChars, out _);
		}
	}

	public partial str Title {
		get {
			return Name.ToLowerInvariant() switch {
				"bash" => Todo.I18n("運行命令"),
				"read" => Todo.I18n("讀取檔案"),
				"write" => Todo.I18n("寫入檔案"),
				"edit" => Todo.I18n("編輯檔案"),
				"glob" => Todo.I18n("尋找檔案"),
				"grep" => Todo.I18n("搜尋內容"),
				"skill" => Todo.I18n("載入技能"),
				"job_list" => Todo.I18n("列出背景任務"),
				"job_output" => Todo.I18n("讀取任務輸出"),
				"job_kill" => Todo.I18n("終止背景任務"),
				"todo_write" => Todo.I18n("更新待辦"),
				"ask_user" => Todo.I18n("向使用者提問"),
				"subagent" => Todo.I18n("派生子智能體"),
				"list_agents" => Todo.I18n("列出子智能體"),
				"interrupt_agent" => Todo.I18n("中斷子智能體"),
				"web_search" => Todo.I18n("網頁搜尋"),
				"web_fetch" => Todo.I18n("網頁擷取"),
				_ => Name,
			};
		}
	}

	public partial str Summary {
		get {
			var N = Name.ToLowerInvariant();
			try {
				using var Doc = JsonDocument.Parse(ArgsJson);
				var Root = Doc.RootElement;
				if (Root.ValueKind != JsonValueKind.Object) {
					return "";
				}

				str? Get(str Key) {
					return Root.TryGetProperty(Key, out var V) && V.ValueKind == JsonValueKind.String
						? V.GetString()
						: null;
				}

				str Pick(params str?[] Candidates) {
					foreach (var One in Candidates) {
						if (!str.IsNullOrWhiteSpace(One)) {
							return FirstLine(One!);
						}
					}
					return "";
				}

				return N switch {
					// 與 dsh 的 bash 行一致：description 是模型給的摘要，舊事件沒有它就退回命令本身。
					"bash" => Pick(Get("description"), Get("command")),
					"skill" => Pick(Get("name")) is { Length: > 0 } SkillName
						? SkillName
						: Todo.I18n("列出可用技能"),
					"read" => Pick(Get("path"), Get("file_path"), Get("description")),
					"write" => Pick(Get("path"), Get("file_path"), Get("description")),
					"edit" => Pick(Get("path"), Get("file_path"), Get("description")),
					"glob" => Pick(Get("pattern"), Get("path")),
					"grep" => Pick(Get("pattern"), Get("query")),
					"web_search" => Pick(Get("query")),
					"web_fetch" => Pick(Get("url")),
					"ask_user" => Pick(Get("question")),
					"subagent" => Pick(Get("prompt"), Get("description")),
					"interrupt_agent" => Pick(Get("agent_id")),
					"job_output" => Pick(Get("job_id")),
					"job_kill" => Pick(Get("job_id")),
					"todo_write" => Root.TryGetProperty("todos", out var Todos)
						&& Todos.ValueKind == JsonValueKind.Array
							? Todo.I18n($"待辦清單 · {Todos.GetArrayLength()} 項")
							: "",
					_ => Pick(
						Get("description"),
						Get("path"),
						Get("file_path"),
						Get("command"),
						Get("pattern"),
						Get("query"),
						Get("url"),
						Get("name"),
						Get("prompt"),
						Get("question")
					),
				};
			} catch (JsonException) {
				// 串流中 args 可能還不是完整 JSON；至少顯示原文第一行，不讓行變成空白。
				var Raw = ArgsJson.Trim();
				return Raw == "{}" ? "" : FirstLine(Raw);
			}
		}
	}

	[Doc("摘要只取第一行，避免多行命令或說明把一行撐爆。")]
	static str FirstLine(str Text) {
		var Nl = Text.IndexOfAny(['\r', '\n']);
		return (Nl < 0 ? Text : Text[..Nl]).Trim();
	}

	public partial str StateText {
		get {
			return State switch {
				EToolState.Running => Todo.I18n("執行中"),
				EToolState.Ok => Todo.I18n("成功"),
				_ => Todo.I18n("失敗"),
			};
		}
	}

	public partial IBrush StateBrush {
		get {
			return State switch {
				EToolState.Running => ChatStyles.StateRunning,
				EToolState.Ok => ChatStyles.StateOk,
				_ => ChatStyles.StateFailed,
			};
		}
	}

	public partial bool IsRunning {
		get {
			return State == EToolState.Running;
		}
	}

	public partial bool IsFailed {
		get {
			return State == EToolState.Failed;
		}
	}

	public partial str ResultDisplay {
		get {
			var Truncated = false;
			var Text = Display.Truncate(Result, ChatStyles.ResultPreviewMaxChars, out Truncated);
			return Text + (Truncated ? "\n" + Todo.I18n($"（已截斷，原文共 {Result.Length} 字）") : "");
		}
	}

	public partial str ResultHeader {
		get {
			return IsFailed
				? Todo.I18n("結果（失敗）")
				: Todo.I18n("結果");
		}
	}

	public partial bool HasElapsed {
		get {
			return ElapsedMs >= 0;
		}
	}

	public partial str ElapsedText {
		get {
			if (ElapsedMs < 0) {
				return "";
			}
			return ElapsedMs < 1000
				? $"{ElapsedMs} ms"
				: $"{ElapsedMs / 1000.0:0.0} s";
		}
	}

	public partial void SetResult(str? Content, bool IsError) {
		// 1: 先存正文，ResultDisplay 是由它推出來的。
		Result = Content ?? "";
		HasResult = true;

		// 2: 狀態只有兩種終態；失敗時連顏色與標題一起換，不讓人以為是成功輸出。
		State = IsError ? EToolState.Failed : EToolState.Ok;

		// 3: 結果不自動展開；訊息流保持一行一行，要看結果再點開整張卡。
		//    （狀態與耗時在標題列已經看得到，不必為了顯示成敗而展開正文。）
		ResultExpanded = false;
	}

	public partial void ToggleArgs() {
		ArgsExpanded = !ArgsExpanded;
	}

	public partial void ToggleResult() {
		ResultExpanded = !ResultExpanded;
	}

	public partial void ToggleCard() {
		// 卡與結果同一開關：整行點擊就是「看／不看這個工具做了甚麼」，兩者沒有理由分頭行動。
		CardExpanded = !CardExpanded;
		ResultExpanded = CardExpanded;
	}
}

public partial class VmChatErrItem {
	public partial VmChatErrItem() {
		Kind = EChatItemKind.Error;
	}
}

public partial class VmChatInfoItem {
	public partial VmChatInfoItem() {
		Kind = EChatItemKind.Info;
	}
}

public partial class VmChatTodoItem {
	public partial str Mark {
		get {
			return Done ? "✓" : "○";
		}
	}

	public partial IBrush MarkBrush {
		get {
			return Done ? ChatStyles.StateOk : AppTheme.TextMuted;
		}
	}
}

public partial class VmChatToolItem {
	[Doc("結果區的顯示條件；複合運算放在這裡，綁定端只看到一個布林。")]
	public partial bool ShowResult {
		get {
			return ResultExpanded && HasResult;
		}
	}
}

public partial class VmChatToolItem {
	[Doc("折疊指示符；展開時朝下，收起時朝右。")]
	public partial bool ShowBody {
		get {
			return CardExpanded && HasResult;
		}
	}

	public partial str HeaderGlyph {
		get {
			return CardExpanded ? "▾" : "▸";
		}
	}
}

public partial class VmChatProcessItem {
	public partial VmChatProcessItem() {
		Kind = EChatItemKind.Info;
	}
}
