namespace Pryts.Ui.Views.Chat;

using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

[Doc("對話流中一項的種類；視圖據此選版式，測試據此斷言。")]
public enum EChatItemKind {
	[Doc("用戶訊息。")]
	User,
	[Doc("助手訊息（可能正在串流）。")]
	Assistant,
	[Doc("工具調用卡片。")]
	Tool,
	[Doc("錯誤。")]
	Error,
	[Doc("系統提示（壓縮、輪次結束等）。")]
	Info,
}

[Doc("工具卡片的狀態。")]
public enum EToolState {
	[Doc("已開始執行，尚無結果。")]
	Running,
	[Doc("執行成功。")]
	Ok,
	[Doc("執行失敗；結果正文是給人看的錯誤說明。")]
	Failed,
}

[Doc($$"""
對話流中一項的基類。

*為何用一個基類＋幾個具體子類*: 版式差異大（氣泡、卡片、錯誤框），但列表要放在同一個
{{nameof(ObservableCollection<>)}} 裡；用型別分支比在單一類上堆一堆「哪種才有值」的欄位乾淨。

*為何屬性都在這裡宣告*: 綁定是逐項建立的（`ItemTemplate` 每次給一個實例），
故每個實例自己帶通知；不共用一份「當前選中項」的狀態。
""")]
public abstract partial class VmChatItem : ObservableObject {
	[Doc("項目種類；建立後不變。")]
	public EChatItemKind Kind { get; set; }
}

[Doc("用戶訊息氣泡。")]
public partial class VmChatUserItem : VmChatItem {
	public VmChatUserItem() {
		Kind = EChatItemKind.User;
	}

	[Doc("用戶文字；可為空（只帶圖片時）。")]
	public str Text {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(DisplayText));
			}
		}
	} = "";

	[Doc("隨訊息送出的圖片張數；只顯示張數，不在氣泡裡解碼縮圖。")]
	public i32 ImageCount {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ImageNote));
				OnPropertyChanged(nameof(HasImages));
			}
		}
	}

	[Doc("是否有圖片；供視圖控制圖片說明那一行的可見性。")]
	public bool HasImages => ImageCount > 0;

	[Doc("圖片說明文字，例如「圖片 2 張」。")]
	public str ImageNote => ImageCount > 0 ? Todo.I18n($"圖片 {ImageCount} 張") : "";

	[Doc("顯示用文字：沒有文字只有圖片時給一句佔位，避免氣泡是空的。")]
	public str DisplayText => str.IsNullOrWhiteSpace(Text)
		? Todo.I18n("（僅圖片）")
		: Text;
}

[Doc("助手訊息氣泡；串流期間由增量不斷追加。")]
public partial class VmChatAssistantItem : VmChatItem {
	public VmChatAssistantItem() {
		Kind = EChatItemKind.Assistant;
	}

	[Doc("正文。串流時由增量追加，結束後被完整回覆覆蓋。")]
	public str Text {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(DisplayText));
			}
		}
	} = "";

	[Doc("思考內容；供應商沒給時為空。")]
	public str Thinking {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasThinking));
			}
		}
	} = "";

	[Doc("是否仍在串流；串流中在氣泡尾部顯示一個游標記號。")]
	public bool IsStreaming {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(StreamingMark));
				OnPropertyChanged(nameof(DisplayText));
			}
		}
	}

	[Doc("串流中的游標；不串流時是空字串。")]
	public str StreamingMark => IsStreaming ? "▍" : "";

	[Doc("是否有思考內容。")]
	public bool HasThinking => !str.IsNullOrWhiteSpace(Thinking);

	[Doc("顯示用正文；空且串流中時顯示一個省略號，讓空白氣泡看起來不是壞掉。")]
	public str DisplayText => Text.Length == 0 && IsStreaming
		? "…"
		: Text;

	[Doc($$"""
	追加一段正文增量。
	#Prm[{{nameof(Delta)}}][本次到達的文字。]
	""")]
	public partial void AppendText(str Delta);

	[Doc("追加一段思考增量。")]
	public partial void AppendThinking(str Delta);

	[Doc("串流結束：標記停止；若正文為空則填一句說明，避免留下一顆空氣泡。")]
	public partial void MarkStreamEnded();
}

[Doc("工具調用卡片：名稱、參數、狀態、結果都可折疊。")]
public partial class VmChatToolItem : VmChatItem {
	public VmChatToolItem() {
		Kind = EChatItemKind.Tool;
	}

	[Doc("工具調用標識；工具結果靠它對回本卡片。")]
	public str ToolCallId { get; set; } = "";

	[Doc("工具名。")]
	public str Name { get; set; } = "";

	[Doc("參數的原始 JSON。")]
	public str ArgsJson { get; set; } = "{}";

	[Doc("參數的顯示用文字；過長時截斷，避免一次把幾百 KB 塞進控件樹。")]
	public str ArgsDisplay => Display.Truncate(ArgsJson, ChatStyles.ArgsPreviewMaxChars, out _);

	[Doc("狀態；由工具結果事件轉換。")]
	public EToolState State {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(StateText));
				OnPropertyChanged(nameof(StateBrush));
				OnPropertyChanged(nameof(IsRunning));
				OnPropertyChanged(nameof(IsFailed));
			}
		}
	}

	[Doc("狀態的顯示文字。")]
	public str StateText => State switch {
		EToolState.Running => Todo.I18n("執行中"),
		EToolState.Ok => Todo.I18n("成功"),
		_ => Todo.I18n("失敗"),
	};

	[Doc("狀態的顯示顏色。")]
	public IBrush StateBrush => State switch {
		EToolState.Running => ChatStyles.StateRunning,
		EToolState.Ok => ChatStyles.StateOk,
		_ => ChatStyles.StateFailed,
	};

	[Doc("是否仍在執行；供視圖顯示「執行中」的樣式。")]
	public bool IsRunning => State == EToolState.Running;

	[Doc("是否失敗。")]
	public bool IsFailed => State == EToolState.Failed;

	[Doc("是否已有結果。")]
	public bool HasResult {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ResultDisplay));
				OnPropertyChanged(nameof(ResultHeader));
			}
		}
	}

	[Doc("結果的完整正文；保留全文是為了讓使用者能複製，不進控件樹。")]
	public str Result {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(ResultDisplay));
				OnPropertyChanged(nameof(ResultHeader));
			}
		}
	} = "";

	[Doc("結果的顯示用文字；過長時截斷並附註原長度。")]
	public str ResultDisplay => Display.Truncate(Result, ChatStyles.ResultPreviewMaxChars, out var Truncated)
		+ (Truncated ? "\n" + Todo.I18n($"（已截斷，原文共 {Result.Length} 字）") : "");

	[Doc("結果區塊的標題；失敗時明講，不讓人以為是成功輸出。")]
	public str ResultHeader => IsFailed
		? Todo.I18n("結果（失敗）")
		: Todo.I18n("結果");

	[Doc("參數區塊是否展開；預設收起，清單才不會一進來就被參數淹沒。")]
	public bool ArgsExpanded {
		get;
		set { SetProperty(ref field, value); }
	}

	[Doc("結果區塊是否展開；預設展開，因為成敗通常是最想看的。")]
	public bool ResultExpanded {
		get;
		set { SetProperty(ref field, value); }
	} = true;

	[Doc($$"""
	設定工具結果。
	#Prm[{{nameof(Content)}}][結果正文。]
	#Prm[{{nameof(IsError)}}][是否失敗。]
	""")]
	public partial void SetResult(str? Content, bool IsError);

	[Doc("切換參數區塊的展開狀態。")]
	public partial void ToggleArgs();

	[Doc("切換結果區塊的展開狀態。")]
	public partial void ToggleResult();
}

[Doc("錯誤氣泡。")]
public partial class VmChatErrItem : VmChatItem {
	public VmChatErrItem() {
		Kind = EChatItemKind.Error;
	}

	[Doc("錯誤訊息。")]
	public str Text { get; set; } = "";
}

[Doc("待辦清單中的一項；唯讀顯示，不提供勾選。")]
public partial class VmChatTodoItem : ObservableObject {
	[Doc("待辦文字。")]
	public str Text { get; set; } = "";

	[Doc("是否已完成。")]
	public bool Done { get; set; }

	[Doc("完成狀態的符號；用符號而不是控件，讓整列都是唯讀文字。")]
	public str Mark => Done ? "✓" : "○";

	[Doc("符號的顏色：完成用成功色，未完成用次要文字色。")]
	public IBrush MarkBrush => Done ? ChatStyles.StateOk : AppTheme.TextMuted;
}

[Doc("系統提示（例如上下文已壓縮、本輪結束原因）。")]
public partial class VmChatInfoItem : VmChatItem {
	public VmChatInfoItem() {
		Kind = EChatItemKind.Info;
	}

	[Doc("提示文字。")]
	public str Text { get; set; } = "";
}
