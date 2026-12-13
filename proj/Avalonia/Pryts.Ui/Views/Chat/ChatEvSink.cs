namespace Pryts.Ui.Views.Chat;

using System.Text;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
{{nameof(IAgentEvSink)}} 的界面實現：把回調轉成對 `VmChat` 的呼叫。

*為何要有這一層而不是讓 Vm 直接實現接口*: Vm 只該有「套用事件」這種語義方法；
把「排到 UI 線程、增量合批、氣泡生命週期」放在接收端，Vm 在測試裡就不必啟動 Avalonia。

*增量合批*: 文字增量每秒可達數十次，逐條排進 UI 隊列會讓小動作塞滿消息迴圈。
故先累積在緩衝區，每次調度只搬一次；開始、結束與已提交事件則立刻處理，
順序仍與事件到達順序一致（同一條 UI 隊列）。

*已提交事件不緩衝*: 它們的順序就是日誌順序，也必須與增量交錯正確，晚一步都可能讓
「完整回覆」先於「最後一段增量」出現。
""")]
public class ChatEvSink : IAgentEvSink {
	[Doc("所屬的對話區 Vm。")]
	public VmChat Owner { get; set; }

	[Doc("本輪所屬的會話 id；使用者中途切走會話後，殘留的增量不能再貼到新會話上。")]
	public str SessId { get; set; } = "";

	[Doc("待搬的正文增量。")]
	readonly StringBuilder _Text = new();

	[Doc("待搬的思考增量。")]
	readonly StringBuilder _Thinking = new();

	[Doc("保護兩個緩衝區；回調可能來自不同執行緒。")]
	readonly object _Lock = new();

	[Doc("是否已排了一次搬運；用整數而不是 bool 是因為要在執行緒間原子地搶。")]
	i32 _FlushScheduled;

	[Doc("建構子；Owner 與會話 id 都不可為空。")]
	public ChatEvSink(VmChat Owner, str SessId) {
		this.Owner = Owner;
		this.SessId = SessId;
	}

	[Doc("本輪是否仍屬於當前顯示的會話。")]
	bool IsCurrent() {
		return Owner.SessionId == SessId;
	}

	public Task OnEv(SessEv Ev, CT Ct) {
		// 已提交事件立刻排給 UI，並與增量共用同一條隊列，順序才不會亂。
		Owner.RunOnUi(() => {
			if (IsCurrent()) {
				Owner.ApplyEv(Ev);
			}
		});
		return Task.CompletedTask;
	}

	public Task OnDelta(AgentDelta Delta, CT Ct) {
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

	[Doc("立刻把緩衝區搬到 UI；可重複呼叫，沒有內容時是空操作。")]
	public void FlushNow() {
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

	[Doc("安排一次搬運；已經排過就不再重複排，等於把這段期間的增量合成一批。")]
	void QueueFlush() {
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
