namespace Pryts.Ui.Views.Chat;

using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

// 實現文件：只放 ChatEvSink 的實現，聲明見 ChatEvSink.cs。

public partial class ChatEvSink {
	public partial ChatEvSink(VmChat Owner, str SessId) {
		this.Owner = Owner;
		this.SessId = SessId;
	}

	private partial bool IsCurrent() {
		return Owner.SessionId == SessId;
	}

	public partial Task OnEv(SessEv Ev, CT Ct) {
		// 已提交事件立刻排給 UI，並與增量共用同一條隊列，順序才不會亂。
		Owner.RunOnUi(() => {
			if (IsCurrent()) {
				Owner.ApplyEv(Ev);
			}
		});
		return Task.CompletedTask;
	}

	public partial Task OnDelta(AgentDelta Delta, CT Ct) {
		switch (Delta.Kind) {
			case EAgentDeltaKind.AssistantStart:
				// 先把上一顆氣泡殘留的增量搬完，再開新氣泡，否則文字會接到錯的氣泡上。
				FlushNow();
				Owner.RunOnUi(() => {
					if (IsCurrent()) {
						Owner.OnAssistantStart();
					}
				});
				break;

			case EAgentDeltaKind.Text:
				if (!str.IsNullOrEmpty(Delta.Text)) {
					lock (_Lock) {
						_Text.Append(Delta.Text);
					}
					QueueFlush();
				}
				break;

			case EAgentDeltaKind.Thinking:
				if (!str.IsNullOrEmpty(Delta.Text)) {
					lock (_Lock) {
						_Thinking.Append(Delta.Text);
					}
					QueueFlush();
				}
				break;

			case EAgentDeltaKind.AssistantEnd:
				// 結束前必須把緩衝區清空：最後一段文字往往就在這裡。
				FlushNow();
				Owner.RunOnUi(() => {
					if (IsCurrent()) {
						Owner.OnAssistantEnd();
					}
				});
				break;

			default:
				break;
		}
		return Task.CompletedTask;
	}

	public partial void FlushNow() {
		str Text;
		str Thinking;
		lock (_Lock) {
			Text = _Text.ToString();
			Thinking = _Thinking.ToString();
			_Text.Clear();
			_Thinking.Clear();
		}
		Interlocked.Exchange(ref _FlushScheduled, 0);
		if (Text.Length == 0 && Thinking.Length == 0) {
			return;
		}
		Owner.RunOnUi(() => {
			if (!IsCurrent()) {
				return;
			}
			if (Text.Length > 0) {
				Owner.OnAssistantText(Text);
			}
			if (Thinking.Length > 0) {
				Owner.OnAssistantThinking(Thinking);
			}
		});
	}

	private partial void QueueFlush() {
		if (Interlocked.Exchange(ref _FlushScheduled, 1) == 1) {
			return;
		}
		Owner.RunOnUi(() => {
			// 進入 UI 線程後先把旗標放下，之後到達的增量才能再排下一次。
			Interlocked.Exchange(ref _FlushScheduled, 0);
			if (!IsCurrent()) {
				// 會話已切走：丟掉這批增量，不再碰畫面。
				lock (_Lock) {
					_Text.Clear();
					_Thinking.Clear();
				}
				return;
			}
			str Text;
			str Thinking;
			lock (_Lock) {
				Text = _Text.ToString();
				Thinking = _Thinking.ToString();
				_Text.Clear();
				_Thinking.Clear();
			}
			if (Text.Length > 0) {
				Owner.OnAssistantText(Text);
			}
			if (Thinking.Length > 0) {
				Owner.OnAssistantThinking(Thinking);
			}
		});
	}
}
