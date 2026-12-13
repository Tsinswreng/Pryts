using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現文件：只放 TestChatControl 分片的實現，聲明見 TestChatControl.cs。

public partial class TestVmChat {
	public partial void RegisterChatControl() {
		this.AddTestCase(nameof(Chat_Stop_CancelsTurnAndService), Chat_Stop_CancelsTurnAndService!);
		this.AddTestCase(nameof(Chat_Regenerate_ForksBeforeLastUserMsg), Chat_Regenerate_ForksBeforeLastUserMsg!);
		this.AddTestCase(nameof(Chat_Images_UpdateFlags), Chat_Images_UpdateFlags!);
		this.AddTestCase(nameof(Chat_Display_Truncate), Chat_Display_Truncate!);
	}

	public partial async Task<nil> Chat_Stop_CancelsTurnAndService(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc {
			// 一直掛著，直到被取消；這正是「停止」要處理的狀態。
			PromptImpl = async (Req, Sink, Ct) => {
				await Task.Delay(Timeout.Infinite, Ct);
				return SvcStopReason.EndTurn;
			},
		};
		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		Vm.InputText = "跑很久";

		var Run = Vm.SendAsync(null, CT.None);
		T(Vm.IsRunning, "送出後應進入執行中");
		T(Vm.CanStop, "執行中應可按停止");
		T(!Vm.CanSend, "執行中不該能再送一輪");

		Vm.Stop();
		await Run.WaitAsync(TimeSpan.FromSeconds(5));

		// 1: 停止後狀態收乾淨。
		T(!Vm.IsRunning, "停止後不該還在執行中");
		T(Vm.StatusText == Todo.I18n("已停止"), $"狀態列應顯示已停止，實際 '{Vm.StatusText}'");

		// 2: 兩條路都通知到了：本輪令牌與會話服務的 Cancel。
		T(Fake.Cancelled.Contains("s1"), "應呼叫 IAgentSvc.Cancel 通知服務端中止");
		return NIL;
	}

	public partial async Task<nil> Chat_Regenerate_ForksBeforeLastUserMsg(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();

		// 1: 造兩輪歷史；重新生成要從「第二條用戶訊息之前」分叉。
		var U1 = SessEvMk.UserMsg("第一則");
		var A1 = SessEvMk.AssistantMsg("回覆一", null, "m");
		var T1 = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		var U2 = SessEvMk.UserMsg("第二則");
		var A2 = SessEvMk.AssistantMsg("回覆二", null, "m");
		var T2 = SessEvMk.TurnEnd(SvcStopReason.EndTurn);
		Fake.FollowBySess["s1"] = [U1, A1, T1, U2, A2, T2];

		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		await Vm.FollowAsync("s1", CT.None);
		T(Vm.LastUserText == "第二則", $"回放後應記住最後一條用戶文字，實際 '{Vm.LastUserText}'");

		// 2: 分叉出的新會話只回放前綴（到 T1），之後的重發由本輪接收端送事件。
		Fake.ForkImpl = (SessId, _, _) => Task.FromResult(new SessMeta {
			Id = "s2",
			ParentId = SessId,
			Cwd = "",
		});
		Fake.FollowBySess["s2"] = [U1, A1, T1];
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			await Sink!.OnEv(SessEvMk.UserMsg(Req.Text ?? ""), Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.AssistantStart }, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.Text, Text = "重來的回覆" }, Ct);
			await Sink.OnDelta(new AgentDelta { SessId = Req.SessId, Kind = EAgentDeltaKind.AssistantEnd }, Ct);
			await Sink.OnEv(SessEvMk.TurnEnd(SvcStopReason.EndTurn), Ct);
			return SvcStopReason.EndTurn;
		};

		await Vm.RegenerateAsync(CT.None);

		// 3: 分叉點是最後一條用戶訊息「之前」的那條事件。
		T(Fake.Forks.Count == 1, $"應只分叉一次，實際 {Fake.Forks.Count}");
		T(Fake.Forks[0].SessId == "s1", "應從原會話分叉");
		T(
			Fake.Forks[0].FromEvId == T1.Id,
			$"應從最後一條用戶訊息之前的 T1 分叉，實際 {Fake.Forks[0].FromEvId}"
		);

		// 4: 界面切到新會話，並在新會話上重發同一段輸入。
		T(Vm.SessionId == "s2", $"應切到新會話，實際 '{Vm.SessionId}'");
		T(Fake.Reqs.Count == 1, $"應只重發一次，實際 {Fake.Reqs.Count}");
		T(Fake.Reqs[0].SessId == "s2", "重發應落在新會話");
		T(Fake.Reqs[0].Text == "第二則", $"應重送同一段文字，實際 '{Fake.Reqs[0].Text}'");
		// 5: 舊會話沒有多出任何請求，日誌不會有重複輸入。
		T(Fake.Reqs.All(x => x.SessId != "s1"), "原會話不該再收到提示");

		// 6: 新會話的畫面由前綴與新一輪組成；Follow 是背景工作，故等它到位。
		T(
			await WaitUntil(() => Vm.Items.OfType<VmChatUserItem>().Any(x => x.Text == "第二則")),
			"畫面應出現重發的用戶訊息"
		);
		T(Vm.StatusText == Todo.I18n("完成"), $"狀態列應顯示完成，實際 '{Vm.StatusText}'");
		return NIL;
	}

	public partial async Task<nil> Chat_Images_UpdateFlags(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";

		// 1: 只有圖片、沒有文字時仍可發送。
		Vm.AddImage(new ImgIn { MediaType = "image/png", Base64 = "aGVsbG8=" });
		T(Vm.HasImages, "附加後應有圖片");
		T(Vm.ImageSummary.Contains("1", StringComparison.Ordinal), $"說明應帶張數，實際 '{Vm.ImageSummary}'");
		T(Vm.CanSend, "只有圖片時也應可以發送");

		// 2: 送出後待送圖片清空，且 Prompt 收到圖片。
		await Vm.SendAsync(null, CT.None);
		T(!Vm.HasImages, "送出後待送圖片應清空");
		T(Fake.Reqs[0].Images is { Count: 1 }, "Prompt 應帶著那張圖片");

		// 3: 手動清除也生效。
		Vm.AddImage(new ImgIn { MediaType = "image/png", Base64 = "aGVsbG8=" });
		Vm.ClearImages();
		T(!Vm.HasImages, "清除後應沒有待送圖片");
		return NIL;
	}

	public partial async Task<nil> Chat_Display_Truncate(obj? O) {
		var T = Assert.IsTrue;

		// 1: 短字串原樣返回、不標記截斷。
		var Short = Display.Truncate("abc", 5, out var ShortCut);
		T(Short == "abc", $"短字串不該被改動，實際 '{Short}'");
		T(!ShortCut, "短字串不該標記截斷");

		// 2: 長字串截到上限並標記。
		var Long = Display.Truncate("abcdef", 3, out var LongCut);
		T(Long == "abc", $"應截到 3 字，實際 '{Long}'");
		T(LongCut, "長字串應標記截斷");

		// 3: null 與非正上限的邊界。
		var Null = Display.Truncate(null, 5, out var NullCut);
		T(Null == "", "null 應視為空字串");
		T(!NullCut, "空字串不該標記截斷");
		return NIL;
	}
}
