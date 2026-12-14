using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現文件：只放 TestChatSend 分片的實現，聲明見 TestChatSend.cs。

public partial class TestVmChat {
	public partial void RegisterChatSend() {
		this.AddTestCase(nameof(Chat_Send_AppendsDeltasIntoAssistantBubble), Chat_Send_AppendsDeltasIntoAssistantBubble!);
		this.AddTestCase(nameof(Chat_Follow_AndSink_DeduplicateSameEvent), Chat_Follow_AndSink_DeduplicateSameEvent!);
		this.AddTestCase(nameof(Chat_Streaming_SetsAssistantMeta), Chat_Streaming_SetsAssistantMeta!);
	}

	public partial async Task<nil> Chat_Send_AppendsDeltasIntoAssistantBubble(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();

		// 1: 依真實順序造假事件：用戶訊息 → 三段增量 → 已提交助手訊息 → 輪次結束。
		var UserEv = SessEvMk.UserMsg("嗨");
		var AsstEv = SessEvMk.AssistantMsg("你好", "先想一下", "fake-model");
		var EndEv = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			T(Sink is not null, "發送時應帶接收端");
			T(Req.Text == "嗨", $"Prompt 應收到輸入文字，實際 '{Req.Text}'");
			await Sink!.OnEv(UserEv, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.AssistantStart }, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.Text, Text = "你" }, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.Text, Text = "好" }, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.Thinking, Text = "先想" }, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.AssistantEnd }, Ct);
			await Sink.OnEv(AsstEv, Ct);
			await Sink.OnEv(EndEv, Ct);
			return SvcStopReason.EndTurn;
		};

		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		Vm.InputText = "嗨";

		await Vm.SendAsync(null, CT.None);

		// 2: 兩顆氣泡，順序與事件一致。
		T(Vm.Items.Count == 2, $"應有 2 項（用戶＋助手），實際 {Vm.Items.Count}");
		T(Vm.Items[0] is VmChatUserItem, "第一項應是用戶訊息");
		var User = (VmChatUserItem)Vm.Items[0];
		T(User.Text == "嗨", $"用戶文字應保留，實際 '{User.Text}'");

		T(Vm.Items[1] is VmChatAssistantItem, "第二項應是助手訊息");
		var Asst = (VmChatAssistantItem)Vm.Items[1];
		// 3: 最終正文是已提交的完整回覆，不是增量碎片。
		T(Asst.Text == "你好", $"助手正文應為已提交的完整內容，實際 '{Asst.Text}'");
		T(Asst.Thinking == "先想一下", $"思考內容應保留，實際 '{Asst.Thinking}'");
		T(!Asst.IsStreaming, "回覆結束後不該還在串流狀態");

		// 4: 發送後的介面狀態。
		T(Vm.StatusText == Todo.I18n("完成"), $"狀態列應顯示完成，實際 '{Vm.StatusText}'");
		T(!Vm.IsRunning, "一輪結束後不該還在執行中");
		T(Vm.InputText == "", "送出後輸入框應清空");
		T(Vm.LastUserText == "嗨", "最後一條用戶訊息應記下來，供重新生成使用");
		return NIL;
	}

	public partial async Task<nil> Chat_Follow_AndSink_DeduplicateSameEvent(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();

		// 1: 同一條事件先由 Follow 回放一次。
		var Same = SessEvMk.UserMsg("只該出現一次");
		Fake.FollowScript = [Same];
		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";

		await Vm.FollowAsync("s1", CT.None);
		T(Vm.Items.Count == 1, $"跟隨應套用 1 條事件，實際 {Vm.Items.Count}");

		// 2: 本輪接收端再送同一條（id 相同），不該重複出現。
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			await Sink!.OnEv(Same, Ct);
			await Sink.OnEv(SessEvMk.TurnEnd(SvcStopReason.EndTurn), Ct);
			return SvcStopReason.EndTurn;
		};
		await Vm.SendAsync("隨便", CT.None);

		T(Vm.Items.Count == 1, $"重複事件應被去重，實際 {Vm.Items.Count} 項");
		T(Vm.Items[0] is VmChatUserItem { Text: "只該出現一次" }, "留下的應是同一條用戶訊息");
		return NIL;
	}
}


public partial class TestVmChat {
	public partial async Task<nil> Chat_Streaming_SetsAssistantMeta(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var TurnEv = SessEvMk.TurnStart();
		var AsstEv = SessEvMk.AssistantMsg("答案", null, "m");
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			await Sink!.OnEv(TurnEv, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.AssistantStart }, Ct);
			await Sink.OnEv(AsstEv, Ct);
			return SvcStopReason.EndTurn;
		};
		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		await Vm.SendAsync("嗨", CT.None);

		var Asst = Vm.Items.OfType<VmChatAssistantItem>().LastOrDefault();
		T(Asst is not null, "應有助手氣泡");
		T(Asst!.EvId == AsstEv.Id, $"EvId 應補上，實際 '{Asst.EvId}'");
		T(!str.IsNullOrWhiteSpace(Asst.TimeText), "TimeText 應非空");
		T(Asst.TurnStartId == TurnEv.Id, $"TurnStartId 應等於本輪 TurnStart，實際 '{Asst.TurnStartId}'");
		return NIL;
	}
}
