using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現文件：只放 TestChatTool 分片的實現，聲明見 TestChatTool.cs。

public partial class TestVmChat {
	public partial void RegisterChatTool() {
		this.AddTestCase(nameof(Chat_ToolCard_TransitionsToFailed), Chat_ToolCard_TransitionsToFailed!);
		this.AddTestCase(nameof(Chat_ToolCard_TogglesArgsAndResult), Chat_ToolCard_TogglesArgsAndResult!);
	}

	public partial async Task<nil> Chat_ToolCard_TransitionsToFailed(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();

		// 1: 用戶訊息 → 工具調用 → 失敗結果 → 輪次結束。
		var Call = new ToolCall { Id = "c1", Name = "echo", ArgsJson = "{\"x\":1}" };
		var Evs = new List<SessEv> {
			SessEvMk.UserMsg("跑工具"),
			SessEvMk.ToolCallEv(Call),
			SessEvMk.ToolResultEv(Call, new ToolOut { Content = "參數不合法：缺少 x", IsError = true }),
			SessEvMk.TurnEnd(SvcStopReason.EndTurn),
		};
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			foreach (var Ev in Evs) {
				await Sink!.OnEv(Ev, Ct);
			}
			return SvcStopReason.EndTurn;
		};

		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		await Vm.SendAsync("跑工具", CT.None);

		// 2: 一張工具卡片，狀態已從「執行中」轉成「失敗」。
		var Cards = Vm.Items.OfType<VmChatToolItem>().ToList();
		T(Cards.Count == 1, $"應有 1 張工具卡片，實際 {Cards.Count}");
		var Card = Cards[0];
		T(Card.ToolCallId == "c1", "卡片應記住調用 id");
		T(Card.Name == "echo", "卡片應顯示工具名");
		T(Card.State == EToolState.Failed, $"狀態應為失敗，實際 {Card.State}");
		T(Card.HasResult, "應有結果");
		T(Card.Result.Contains("參數不合法", StringComparison.Ordinal), "結果正文應原樣保留");
		T(Card.IsFailed, "IsFailed 應為真");
		T(Card.StateText == Todo.I18n("失敗"), $"狀態文字應為失敗，實際 '{Card.StateText}'");
		T(ReferenceEquals(Card.StateBrush, ChatStyles.StateFailed), "狀態顏色應是失敗色");
		return NIL;
	}

	public partial async Task<nil> Chat_ToolCard_TogglesArgsAndResult(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Call = new ToolCall { Id = "c2", Name = "echo", ArgsJson = "{\"y\":2}" };
		var Evs = new List<SessEv> {
			SessEvMk.ToolCallEv(Call),
			SessEvMk.ToolResultEv(Call, new ToolOut { Content = "ok" }),
		};
		Fake.PromptImpl = async (Req, Sink, Ct) => {
			foreach (var Ev in Evs) {
				await Sink!.OnEv(Ev, Ct);
			}
			return SvcStopReason.EndTurn;
		};

		var Vm = MkVm(Fake);
		Vm.SessionId = "s1";
		await Vm.SendAsync("跑", CT.None);

		var Card = Vm.Items.OfType<VmChatToolItem>().Single();
		// 1: 預設全收起：訊息流是一行一行的，要看再點開（與 DSH 的行形態一致）。
		T(!Card.ArgsExpanded, "參數預設應收起");
		T(!Card.ResultExpanded, "結果預設應收起");
		T(Card.ArgsDisplay.Contains("\"y\":2", StringComparison.Ordinal), "參數文字應可取得");

		// 2: 切換後狀態翻轉。
		Card.ToggleArgs();
		T(Card.ArgsExpanded, "切換後參數應展開");
		Card.ToggleResult();
		T(Card.ResultExpanded, "切換後結果應展開");
		Card.ToggleArgs();
		T(!Card.ArgsExpanded, "再切換一次應回到收起");
		return NIL;
	}
}
