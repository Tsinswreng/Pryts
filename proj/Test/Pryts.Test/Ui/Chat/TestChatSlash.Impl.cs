using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Ui.Views.Chat;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 實現文件：只放 TestChatSlash 分片的實現，聲明見 TestChatSlash.cs。

public partial class TestVmChat {
	public partial void RegisterChatSlash() {
		this.AddTestCase(nameof(Slash_Parse_Basics), Slash_Parse_Basics!);
		this.AddTestCase(nameof(Slash_Clear_NewSessionSameCwd), Slash_Clear_NewSessionSameCwd!);
		this.AddTestCase(nameof(Slash_Compact_ForcesAndReports), Slash_Compact_ForcesAndReports!);
		this.AddTestCase(nameof(Slash_Model_ShowsAndSwitches), Slash_Model_ShowsAndSwitches!);
		this.AddTestCase(nameof(Slash_Perm_ShowsAndSwitches), Slash_Perm_ShowsAndSwitches!);
		this.AddTestCase(nameof(Slash_Unknown_NotSent), Slash_Unknown_NotSent!);
		this.AddTestCase(nameof(Slash_NormalText_SendsToModel), Slash_NormalText_SendsToModel!);
	}

	public partial async Task<nil> Slash_Parse_Basics(obj? O) {
		var T = Assert.IsTrue;

		// 1: 普通文字不是命令。
		T(SlashCmd.Parse("你好").Kind == ESlashCmdKind.None, "普通文字應是 None");
		T(SlashCmd.Parse("  /clear  ").Kind == ESlashCmdKind.Clear, "前後空白也要認得 /clear");

		// 2: 名稱不分大小寫，參數原樣保留（含空白）。
		var Model = SlashCmd.Parse("/MODEL deepseek reasoner");
		T(Model.Kind == ESlashCmdKind.Model, "應認得 /model");
		T(Model.Name == "model", "命令名應轉小寫");
		T(Model.Arg == "deepseek reasoner", $"參數應保留，實際 '{Model.Arg}'");

		// 3: 無參數與未知命令。
		T(SlashCmd.Parse("/perm").Arg == "", "無參數時 Arg 應是空字串");
		T(SlashCmd.Parse("/bogus x").Kind == ESlashCmdKind.Unknown, "認不得的命令應是 Unknown");
		T(SlashCmd.Parse("/").Kind == ESlashCmdKind.Unknown, "只有斜線也算未知命令");
		return NIL;
	}

	public partial async Task<nil> Slash_Clear_NewSessionSameCwd(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Meta = await Store.Create(new SessMeta { Cwd = "/work/dir", Model = "m1", Title = "舊" }, CT.None);
		var Fake = new FakeAgentSvc();
		var Vm = VmChat.Mk(Fake, Store, new FakeCompactor());
		Vm.SessionId = Meta.Id;

		await Vm.SendAsync("/clear", CT.None);

		// 1: 新會話沿用工作目錄與模型。
		T(Fake.Created.Count == 1, $"應建立 1 個會話，實際 {Fake.Created.Count}");
		T(Fake.Created[0].Cwd == "/work/dir", $"應沿用 cwd，實際 '{Fake.Created[0].Cwd}'");
		T(Fake.Created[0].Model == "m1", $"應沿用模型，實際 '{Fake.Created[0].Model}'");

		// 2: 切到新會話；舊會話仍在存儲裡。
		T(Vm.SessionId == "new-1", $"應切到新會話，實際 '{Vm.SessionId}'");
		T(Store.Metas.ContainsKey(Meta.Id), "舊會話不該被刪");

		// 3: 命令不進日誌、不送模型。
		T(Fake.Reqs.Count == 0, "命令不該送模型");
		T(!Store.Evs.ContainsKey(Vm.SessionId) || Store.Evs[Vm.SessionId].Count == 0, "命令不該寫事件");

		// 4: 有提示氣泡。
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("已清空", StringComparison.Ordinal)),
			"應顯示清空提示"
		);
		T(Vm.InputText == "", "送出命令後輸入框應清空");
		return NIL;
	}

	public partial async Task<nil> Slash_Compact_ForcesAndReports(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Compactor = new FakeCompactor { Result = true };
		var Vm = VmChat.Mk(Fake, new FakeSessionStore(), Compactor);
		Vm.SessionId = "s1";

		await Vm.SendAsync("/compact", CT.None);
		T(Compactor.ForceCalls == 1, $"應呼叫 ForceCompact 一次，實際 {Compactor.ForceCalls}");
		T(Compactor.MaybeCalls == 0, "立即壓縮不該走閾值判斷");
		T(Fake.Reqs.Count == 0, "命令不該送模型");
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("已壓縮", StringComparison.Ordinal)),
			"應回報已壓縮"
		);

		// 歷史太短：ForceCompact 回 false 時要說清楚。
		Compactor.Result = false;
		await Vm.SendAsync("/compact", CT.None);
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("歷史太短", StringComparison.Ordinal)),
			"應回報歷史太短"
		);
		return NIL;
	}

	public partial async Task<nil> Slash_Model_ShowsAndSwitches(obj? O) {
		var T = Assert.IsTrue;
		var Store = new FakeSessionStore();
		var Meta = await Store.Create(new SessMeta { Cwd = "/w", Model = "old-model" }, CT.None);
		var Fake = new FakeAgentSvc();
		var Vm = VmChat.Mk(Fake, Store, new FakeCompactor());
		Vm.SessionId = Meta.Id;

		// 1: 查詢顯示當前模型。
		await Vm.SendAsync("/model", CT.None);
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("old-model", StringComparison.Ordinal)),
			"查詢應顯示當前模型"
		);

		// 2: 切換寫回中繼資料並回顯。
		await Vm.SendAsync("/model deepseek-reasoner", CT.None);
		T(Store.Metas[Meta.Id].Model == "deepseek-reasoner", $"中繼資料應更新，實際 '{Store.Metas[Meta.Id].Model}'");
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("deepseek-reasoner", StringComparison.Ordinal)),
			"應回顯新模型"
		);

		// 3: 命令不送模型。
		T(Fake.Reqs.Count == 0, "命令不該送模型");
		return NIL;
	}

	public partial async Task<nil> Slash_Perm_ShowsAndSwitches(obj? O) {
		var T = Assert.IsTrue;
		var Current = "full";
		var Written = new List<str>();
		var Fake = new FakeAgentSvc();
		var Vm = VmChat.Mk(Fake, new FakeSessionStore(), new FakeCompactor());
		Vm.SessionId = "s1";
		Vm.ReadPermCfg = () => Current;
		Vm.WritePermCfg = v => {
			Written.Add(v);
			Current = v;
		};

		// 1: 查詢顯示當前權限。
		await Vm.SendAsync("/perm", CT.None);
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("完全", StringComparison.Ordinal)),
			"查詢應顯示完全權限"
		);

		// 2: 切只讀會寫入並回顯。
		await Vm.SendAsync("/perm readonly", CT.None);
		T(Written.Count == 1 && Written[0] == "readonly", $"應寫入 readonly，實際 [{string.Join(",", Written)}]");
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("只讀", StringComparison.Ordinal)),
			"應回顯只讀"
		);

		// 3: 非法參數給用法，不寫入。
		await Vm.SendAsync("/perm nope", CT.None);
		T(Written.Count == 1, "非法參數不該寫入");
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("用法", StringComparison.Ordinal)),
			"應提示用法"
		);
		T(Fake.Reqs.Count == 0, "命令不該送模型");
		return NIL;
	}

	public partial async Task<nil> Slash_Unknown_NotSent(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Vm = VmChat.Mk(Fake, new FakeSessionStore(), new FakeCompactor());
		Vm.SessionId = "s1";

		await Vm.SendAsync("/bogus 123", CT.None);

		T(Fake.Reqs.Count == 0, "未知命令不該送模型");
		T(Vm.LastUserText == "", "命令不該被當成最後一條用戶訊息");
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("未知命令", StringComparison.Ordinal)),
			"應顯示未知命令"
		);
		T(
			Vm.Items.OfType<VmChatInfoItem>().Any(x => x.Text.Contains("/clear", StringComparison.Ordinal)),
			"應列出可用命令"
		);
		return NIL;
	}

	public partial async Task<nil> Slash_NormalText_SendsToModel(obj? O) {
		var T = Assert.IsTrue;
		var Fake = new FakeAgentSvc();
		var Vm = VmChat.Mk(Fake, new FakeSessionStore(), new FakeCompactor());
		Vm.SessionId = "s1";

		await Vm.SendAsync("普通的一句話", CT.None);

		T(Fake.Reqs.Count == 1, $"普通文字應送模型，實際 {Fake.Reqs.Count} 次");
		T(Fake.Reqs[0].Text == "普通的一句話", "送出的內容應原樣");
		T(Vm.LastUserText == "普通的一句話", "應記住最後一條用戶訊息");
		return NIL;
	}
}
