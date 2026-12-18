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
		this.AddTestCase(nameof(Chat_ToolRow_TitleAndSummary), Chat_ToolRow_TitleAndSummary!);
		this.AddTestCase(nameof(Chat_Assistant_ThinkingPreviewAndActions), Chat_Assistant_ThinkingPreviewAndActions!);
	}

	public partial async Task<nil> Chat_ToolRow_TitleAndSummary(obj? O) {
		var T = Assert.IsTrue;

		// 1: skill 行顯示「載入技能 · 技能名」，不再只有原始工具名。
		var Skill = new VmChatToolItem {
			Name = "skill",
			ArgsJson = """{"name":"tsinswreng-ui-design"}""",
		};
		T(Skill.Title == Todo.I18n("載入技能"), $"skill 的標題應為載入技能，實際 '{Skill.Title}'");
		T(Skill.Summary == "tsinswreng-ui-design", $"skill 摘要應是技能名，實際 '{Skill.Summary}'");

		// 2: bash 有 description 用 description，舊事件沒有 description 才退回 command 第一行。
		var Bash = new VmChatToolItem {
			Name = "bash",
			ArgsJson = """{"description":"Read app theme color declarations","command":"cat foo"}""",
		};
		T(Bash.Title == Todo.I18n("運行命令"), $"bash 的標題應為運行命令，實際 '{Bash.Title}'");
		T(Bash.Summary == "Read app theme color declarations", $"bash 摘要應取 description，實際 '{Bash.Summary}'");
		var OldBash = new VmChatToolItem {
			Name = "bash",
			ArgsJson = """{"command":"echo hi"}""",
		};
		T(OldBash.Summary == "echo hi", $"缺 description 時應退回 command，實際 '{OldBash.Summary}'");

		// 3: 檔類工具取路徑，不各自再寫一套摘要規則。
		var Read = new VmChatToolItem {
			Name = "read",
			ArgsJson = """{"path":"src/a.cs"}""",
		};
		T(Read.Title == Todo.I18n("讀取檔案"), $"read 的標題應為讀取檔案，實際 '{Read.Title}'");
		T(Read.Summary == "src/a.cs", $"read 摘要應為路徑，實際 '{Read.Summary}'");
		return NIL;
	}

	public partial async Task<nil> Chat_Assistant_ThinkingPreviewAndActions(obj? O) {
		var T = Assert.IsTrue;
		var LongLine = new string('x', 80);
		var Item = new VmChatAssistantItem { Thinking = LongLine + "\nsecond line" };

		// 1: 預覽由 TextBlock 依實際寬度省略，不在 60 字處先手動截掉。
		T(Item.ThinkingHeader.Contains(LongLine, StringComparison.Ordinal), "思考預覽不應手動截在 60 字");
		T(!Item.ThinkingHeader.Contains("▸", StringComparison.Ordinal), "箭頭應由獨立控件顯示");

		// 2: 有思考內容時底部操作列收起（操作改放思考列最左側按鈕），無思考才留底部列。
		T(!Item.ShowActions, "有思考時底部操作列應收起");
		Item.Text = "正文";
		T(!Item.ShowActions, "即使有正文，有思考時底部操作列仍收起");
		var BodyOnly = new VmChatAssistantItem { Text = "只有正文" };
		T(BodyOnly.ShowActions, "沒有思考的助手正文仍應顯示底部操作列");

		// 3: 箭頭狀態跟隨展開。
		T(Item.ThinkingChevron == "▸", "預設收起時箭頭應朝右");
		Item.ThinkingExpanded = true;
		T(Item.ThinkingChevron == "▾", "展開後箭頭應朝下");
		return NIL;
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
