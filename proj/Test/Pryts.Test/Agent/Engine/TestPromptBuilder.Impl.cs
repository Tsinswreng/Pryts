using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 實現文件：只放 TestPromptBuilder 分片的實現，聲明見 TestPromptBuilder.cs。

public partial class TestAgentEngine {
	public partial void RegisterPromptBuilder() {
		this.AddTestCase(nameof(Prompt_System_HasFiveSections), Prompt_System_HasFiveSections!);
		this.AddTestCase(nameof(Prompt_AgentDocs_FarToNear), Prompt_AgentDocs_FarToNear!);
		this.AddTestCase(nameof(Prompt_Skills_NameAndDescriptionOnly), Prompt_Skills_NameAndDescriptionOnly!);
		this.AddTestCase(nameof(Prompt_History_Projection), Prompt_History_Projection!);
		this.AddTestCase(nameof(Prompt_History_CompactedReplaced), Prompt_History_CompactedReplaced!);
		this.AddTestCase(nameof(Prompt_SystemPrompt_OverridesBaseOnly), Prompt_SystemPrompt_OverridesBaseOnly!);
	}

	public partial async Task<nil> Prompt_System_HasFiveSections(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();

		// 1: 佈置工作目錄：一份 AGENTS.md 與一個工具。
		await File.WriteAllTextAsync(Path.Combine(Env.Cwd, "AGENTS.md"), "PROJECT-RULE-42：先讀後寫。", CT.None);
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "echo_tool", Description = "回聲工具說明" },
		});

		// 2: 組裝系統提示。
		var Sys = await Env.PromptBuilder.BuildSystem("S1", Env.Cwd, CT.None);

		// 3: 五段都在，且每段的內容確實來自對應來源。
		T(Sys.Contains("【基礎指令】", StringComparison.Ordinal), "缺基礎指令段");
		T(Sys.Contains("【環境事實】", StringComparison.Ordinal), "缺環境事實段");
		T(Sys.Contains("【說明檔】", StringComparison.Ordinal), "缺說明檔段");
		T(Sys.Contains("【工具清單】", StringComparison.Ordinal), "缺工具清單段");
		T(Sys.Contains("【技能清單】", StringComparison.Ordinal), "缺技能清單段");
		T(Sys.Contains("PROJECT-RULE-42", StringComparison.Ordinal), "說明檔內容應原樣帶入");
		T(Sys.Contains("echo_tool", StringComparison.Ordinal), "工具名稱應列出");
		T(Sys.Contains("回聲工具說明", StringComparison.Ordinal), "工具說明應列出");
		T(Sys.Contains(Env.Cwd, StringComparison.Ordinal), "環境事實應含工作目錄");
		T(Sys.Contains("作業系統", StringComparison.Ordinal), "環境事實應含作業系統");
		// 基礎指令的幾個要點必須在，否則模型行為會退化而測試看不出來。
		T(Sys.Contains("先讀後寫", StringComparison.Ordinal), "基礎指令應要求先讀後寫");
		T(Sys.Contains("不臆造", StringComparison.Ordinal), "基礎指令應要求不臆造");
		return NIL;
	}

	public partial async Task<nil> Prompt_AgentDocs_FarToNear(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();

		// 1: 造三層：BaseDir/AGENTS.md（最遠）、Cwd/AGENTS.md（較近）、Cwd/sub（工作目錄）。
		var Sub = Path.Combine(Env.Cwd, "sub");
		Directory.CreateDirectory(Sub);
		await File.WriteAllTextAsync(Path.Combine(Env.BaseDir, "AGENTS.md"), "FAR-DOC-MARKER", CT.None);
		await File.WriteAllTextAsync(Path.Combine(Env.Cwd, "AGENTS.md"), "NEAR-DOC-MARKER", CT.None);

		var Sys = await Env.PromptBuilder.BuildSystem("S1", Sub, CT.None);
		var FarAt = Sys.IndexOf("FAR-DOC-MARKER", StringComparison.Ordinal);
		var NearAt = Sys.IndexOf("NEAR-DOC-MARKER", StringComparison.Ordinal);
		T(FarAt >= 0, "上層的 AGENTS.md 應被帶入");
		T(NearAt >= 0, "工作目錄上層的 AGENTS.md 應被帶入");
		T(FarAt < NearAt, "由遠及近：上層說明檔應排在較近的之前");
		return NIL;
	}

	public partial async Task<nil> Prompt_Skills_NameAndDescriptionOnly(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();

		// 1: 造兩個技能，其中一個用折疊塊寫描述，驗證解析器能吃倉庫裡既有的寫法。
		var SkillA = Path.Combine(Env.Cwd, ".agents", "skills", "demo-a");
		var SkillB = Path.Combine(Env.Cwd, ".agents", "skills", "demo-b");
		Directory.CreateDirectory(SkillA);
		Directory.CreateDirectory(SkillB);
		await File.WriteAllTextAsync(Path.Combine(SkillA, "SKILL.md"), """
---

name: demo-a

description: 甲技能的描述

---

這是正文，不該進系統提示：BODY-MARKER-XYZ
""", CT.None);
		await File.WriteAllTextAsync(Path.Combine(SkillB, "SKILL.md"), """
---

name: demo-b

description: >
  折疊描述的
  第二行

---
正文
""", CT.None);

		var Sys = await Env.PromptBuilder.BuildSystem("S1", Env.Cwd, CT.None);
		T(Sys.Contains("demo-a", StringComparison.Ordinal), "技能名稱應列出");
		T(Sys.Contains("甲技能的描述", StringComparison.Ordinal), "技能描述應列出");
		T(Sys.Contains("折疊描述的 第二行", StringComparison.Ordinal), "折疊塊描述應被拼成一行");
		T(!Sys.Contains("BODY-MARKER-XYZ", StringComparison.Ordinal), "技能正文不該進系統提示");
		return NIL;
	}

	public partial async Task<nil> Prompt_History_Projection(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 1: 按真實寫入順序造一串事件：輪次邊界、用戶、助手、工具、用量、錯誤。
		var Call = new ToolCall { Id = "c1", Name = "echo", ArgsJson = "{\"x\":1}" };
		await Env.Store.Append(Meta.Id, SessEvMk.TurnStart(), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("第一問"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("第一答", null, "m"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.ToolCallEv(Call), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.ToolResultEv(Call, new ToolOut { Content = "工具輸出" }), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UsageEv("m", 10, 5, null), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.ErrEv("一次無害的錯誤", "未提交的文字"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.TurnEnd(SvcStopReason.EndTurn), CT.None);

		// 2: 投影只該得到模型可見的三條：User、Assistant（帶工具調用）、Tool。
		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 3, $"應投影出 3 條訊息，實際 {Hist.Count}");
		T(Hist[0].Role == EMsgRole.User, "第一條應是用戶訊息");
		T(Hist[0].Text == "第一問", "用戶正文應保留");
		T(Hist[1].Role == EMsgRole.Assistant, "第二條應是助手訊息");
		T(Hist[1].ToolCalls is { Count: 1 }, "助手訊息應帶 1 個工具調用");
		var Calls = Hist[1].ToolCalls!;
		T(Calls[0].Id == "c1" && Calls[0].Name == "echo", "工具調用的 id 與名稱應保留");
		T(Hist[2].Role == EMsgRole.Tool, "第三條應是工具結果");
		T(Hist[2].ToolCallId == "c1", "工具結果應以 ToolCallId 對回調用");
		T(Hist[2].ToolContent == "工具輸出", "工具結果正文應保留");
		// 錯誤事件不是模型可見內容，其中斷正文不得混進歷史。
		T(
			!Hist.Any(x => (x.Text ?? "").Contains("未提交的文字", StringComparison.Ordinal)),
			"Err 事件的中斷正文不該進模型歷史"
		);
		return NIL;
	}

	public partial async Task<nil> Prompt_History_CompactedReplaced(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 1: 先有舊歷史，再追加壓縮摘要，最後追加一條新用戶訊息。
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("舊問題"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("舊回答", null, "m"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.CompactEv("這是舊對話的摘要"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("新問題"), CT.None);

		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 2, $"壓縮後應只剩摘要與新訊息，實際 {Hist.Count} 條");
		T(Hist[0].Text!.Contains("這是舊對話的摘要", StringComparison.Ordinal), "摘要應成為歷史起點");
		T(Hist[0].Text!.Contains("已壓縮", StringComparison.Ordinal), "摘要應標明歷史被壓縮過");
		T(Hist[1].Text == "新問題", "壓縮事件之後的訊息應保留");
		T(
			!Hist.Any(x => (x.Text ?? "").Contains("舊回答", StringComparison.Ordinal)),
			"壓縮事件之前的助手回覆不該再出現"
		);
		return NIL;
	}
}


public partial class TestAgentEngine {
	public partial async Task<nil> Prompt_SystemPrompt_OverridesBaseOnly(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		await File.WriteAllTextAsync(Path.Combine(Env.Cwd, "AGENTS.md"), "DOC-MARKER-7", CT.None);
		Env.Tools.All.Add(new FakeTool {
			Def = new ToolDef { Name = "echo_tool", Description = "回聲工具" },
		});

		// 1: 先用 UpdateMeta 寫入覆寫（與 `/sys-prompt` 續用會話走同一條路）。
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		Meta.SystemPrompt = "你是一隻貓。喵。";
		await Env.Store.UpdateMeta(Meta, CT.None);

		// 2: 覆寫生效：原本的基礎指令不見了，換成會話指定的那一段。
		var Sys = await Env.PromptBuilder.BuildSystem(Meta.Id, Env.Cwd, CT.None);
		T(Sys.Contains("你是一隻貓", StringComparison.Ordinal), "應使用會話級系統提示");
		T(!Sys.Contains("【基礎指令】", StringComparison.Ordinal), "原本的基礎指令應被取代");

		// 3: 其餘四段照常追加，模型仍看得到事實與工具。
		T(Sys.Contains("【環境事實】", StringComparison.Ordinal), "環境事實不該被覆寫");
		T(Sys.Contains("【說明檔】", StringComparison.Ordinal), "說明檔不該被覆寫");
		T(Sys.Contains("DOC-MARKER-7", StringComparison.Ordinal), "說明檔內容應在");
		T(Sys.Contains("【工具清單】", StringComparison.Ordinal), "工具清單不該被覆寫");
		T(Sys.Contains("echo_tool", StringComparison.Ordinal), "工具名稱應在");
		T(Sys.Contains("【技能清單】", StringComparison.Ordinal), "技能清單不該被覆寫");
		return NIL;
	}
}
