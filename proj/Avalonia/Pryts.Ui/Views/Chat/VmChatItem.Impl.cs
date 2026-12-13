namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

// 實現文件：只放各項目 Vm 的行為實現，聲明見 VmChatItem.cs。

public partial class VmChatAssistantItem {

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
