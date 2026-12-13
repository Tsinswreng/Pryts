namespace Pryts.Ui.Views.Chat;

using Avalonia.Media;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

// 實現文件：只放各項目 Vm 的建構子、計算屬性與行為，聲明見 VmChatItem.cs。

public partial class VmChatUserItem {
	public partial VmChatUserItem() {
		Kind = EChatItemKind.User;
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

	public partial str ThinkingHeader {
		get {
			if (ThinkingExpanded) {
				return Todo.I18n("思考過程（收起）");
			}
			// 串流中還沒展開時給一個「正在想」的提示，讓等待有回應。
			return IsStreaming
				? Todo.I18n("思考中…")
				: Todo.I18n("思考過程（展開）");
		}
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
		// 串流結束卻一個字都沒有（例如供應商只給用量）：留一句說明，
		// 否則界面會出現一顆沒有內容、看起來像壞掉的氣泡。
		if (str.IsNullOrWhiteSpace(Text)) {
			Text = Todo.I18n("（本步沒有文字回覆）");
		}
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

		// 3: 結果預設展開：使用者最想知道的是「做了什麼、成了沒有」。
		ResultExpanded = true;
	}

	public partial void ToggleArgs() {
		ArgsExpanded = !ArgsExpanded;
	}

	public partial void ToggleResult() {
		ResultExpanded = !ResultExpanded;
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
