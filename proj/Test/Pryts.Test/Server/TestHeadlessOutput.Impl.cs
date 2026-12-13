using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Pryts.Server.Headless;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 實現文件：只放 TestHeadlessOutput 分片的實現，聲明見 TestHeadlessOutput.cs。

public partial class TestHeadless {
	public partial void RegisterHeadlessOutput() {
		this.AddTestCase(nameof(Output_HumanMode_SplitsStreams), Output_HumanMode_SplitsStreams!);
		this.AddTestCase(nameof(Output_JsonMode_AllEventsToStdout), Output_JsonMode_AllEventsToStdout!);
		this.AddTestCase(nameof(Output_ToolLines_SummarizeAndClip), Output_ToolLines_SummarizeAndClip!);
		this.AddTestCase(nameof(Output_ListLine_FormatsMeta), Output_ListLine_FormatsMeta!);
		this.AddTestCase(nameof(Output_ErrHint_ForApiKey), Output_ErrHint_ForApiKey!);
	}

	public partial async Task<nil> Output_HumanMode_SplitsStreams(obj? O) {
		var T = Assert.IsTrue;
		var C = new Captured(Json: false);
		var Call = new ToolCall { Id = "c1", Name = "echo", ArgsJson = "{\"x\":1}" };

		C.Output.EmitEv(SessEvMk.UserMsg("不該出現在輸出裡的問題"));
		C.Output.EmitEv(SessEvMk.ToolCallEv(Call));
		C.Output.EmitEv(SessEvMk.ToolResultEv(Call, new ToolOut { Content = "ok" }));
		C.Output.EmitEv(SessEvMk.AssistantMsg("答案是 42", null, "m"));
		C.Output.EmitEv(SessEvMk.TurnEnd(SvcStopReason.EndTurn));

		// 1: 標準輸出只有正文，一行。
		var Stdout = C.Stdout.ToString();
		T(
			Stdout == "答案是 42" + Environment.NewLine,
			$"標準輸出應只有正文，實際 '{Stdout}'"
		);
		T(!Stdout.Contains("不該出現", StringComparison.Ordinal), "用戶訊息不該進標準輸出");
		T(!Stdout.Contains("[工具]", StringComparison.Ordinal), "工具摘要不該進標準輸出");

		// 2: 工具與輪次摘要進標準錯誤。
		var Stderr = C.Stderr.ToString();
		T(Stderr.Contains("[工具] echo", StringComparison.Ordinal), $"標準錯誤應有工具調用，實際 '{Stderr}'");
		T(Stderr.Contains("[工具結果] echo: ok", StringComparison.Ordinal), "標準錯誤應有工具結果");
		T(Stderr.Contains("[結束] end_turn", StringComparison.Ordinal), "標準錯誤應有輪次結束原因");
		return NIL;
	}

	public partial async Task<nil> Output_JsonMode_AllEventsToStdout(obj? O) {
		var T = Assert.IsTrue;
		var C = new Captured(Json: true);
		var Call = new ToolCall { Id = "c1", Name = "echo", ArgsJson = "{}" };

		C.Output.EmitEv(SessEvMk.UserMsg("問題"));
		C.Output.EmitEv(SessEvMk.ToolCallEv(Call));
		C.Output.EmitEv(SessEvMk.ToolResultEv(Call, new ToolOut { Content = "ok" }));
		C.Output.EmitEv(SessEvMk.AssistantMsg("答案", null, "m"));
		C.Output.EmitEv(SessEvMk.TurnEnd(SvcStopReason.EndTurn));

		var Lines = C.Stdout
			.ToString()
			.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
		T(Lines.Length == 5, $"應有 5 行事件，實際 {Lines.Length}");
		T(Lines.All(x => x.StartsWith('{')), "每行都應是 JSON 物件");
		// 逐行解析：中文在 JSON 裡是轉義序列，比字串包含會誤判。
		var Found = false;
		foreach (var Line in Lines) {
			using var Doc = JsonDocument.Parse(Line);
			var Root = Doc.RootElement;
			if (Root.TryGetProperty("Type", out var Type)
				&& Type.GetString() == nameof(ESessEvType.AssistantMsg)
				&& Root.TryGetProperty("Text", out var Text)
				&& Text.GetString() == "答案") {
				Found = true;
			}
		}
		T(Found, "正文那條事件應完整出現在 JSONL 裡：" + string.Join(" | ", Lines));
		T(C.Stderr.ToString() == "", "JSON 模式不該再往標準錯誤寫摘要");
		return NIL;
	}

	public partial async Task<nil> Output_ToolLines_SummarizeAndClip(obj? O) {
		var T = Assert.IsTrue;

		// 1: 調用摘要壓成單行，帶工具名與參數。
		var Call = new ToolCall { Id = "c1", Name = "echo", ArgsJson = "第一行\n第二行" };
		var CallLine = HeadlessOutput.MkToolCallLine(SessEvMk.ToolCallEv(Call));
		T(CallLine.Contains("echo", StringComparison.Ordinal), "應帶工具名");
		T(!CallLine.Contains('\n'), "摘要應壓成單行");
		T(CallLine.Contains("第一行 第二行", StringComparison.Ordinal), "換行應被壓成空格");

		// 2: 失敗結果有標記，超長內容截斷。
		var Long = new str('x', 600);
		var LongEv = SessEvMk.ToolResultEv(Call, new ToolOut { Content = Long, IsError = true });
		var LongLine = HeadlessOutput.MkToolResultLine(LongEv);
		T(LongLine.StartsWith("[工具結果失敗]", StringComparison.Ordinal), $"失敗應有標記，實際 '{LongLine[..20]}'");
		T(LongLine.EndsWith("…", StringComparison.Ordinal), "超長內容應截斷");
		T(LongLine.Length < 600, "截斷後不該保留全文");
		return NIL;
	}

	public partial async Task<nil> Output_ErrHint_ForApiKey(obj? O) {
		var T = Assert.IsTrue;

		// 1: 缺金鑰的訊息要換成人看得懂、做得到的建議。
		var Hint = HeadlessOutput.MkHint(
			"模型串流失敗：[config] config value is empty: KeysAppCfg.ApiKey"
		);
		T(Hint is not null, "缺金鑰時應有提示");
		T(Hint!.Contains("API 金鑰", StringComparison.Ordinal), $"提示應提到 API 金鑰，實際 '{Hint}'");
		T(Hint.Contains("設定", StringComparison.Ordinal), "提示應說去哪裡填");

		// 2: 一般錯誤不硬塞提示。
		T(HeadlessOutput.MkHint("工具不存在") is null, "一般錯誤不該有提示");

		// 3: EmitErr 會把錯誤與提示各印一行，且都在標準錯誤。
		var C = new Captured(Json: false);
		C.Output.EmitErr("模型串流失敗：[config] config value is empty: KeysAppCfg.ApiKey");
		var Stderr = C.Stderr.ToString();
		T(Stderr.Contains("[錯誤]", StringComparison.Ordinal), "應印錯誤本體");
		T(Stderr.Contains("[提示]", StringComparison.Ordinal), "應印提示");
		T(C.Stdout.ToString() == "", "錯誤不該進標準輸出");
		return NIL;
	}

	public partial async Task<nil> Output_ListLine_FormatsMeta(obj? O) {
		var T = Assert.IsTrue;
		var Ms = 1_700_000_000_000L;
		var Meta = new SessMeta { Id = "01ABC", Title = "除錯會話", UpdatedAt = Ms };

		var Line = HeadlessOutput.MkListLine(Meta);
		var Parts = Line.Split('\t');
		T(Parts.Length == 3, $"應為三欄，實際 {Parts.Length} 欄：'{Line}'");
		T(Parts[0] == "01ABC", "第一欄應是 id");
		T(Parts[1] == "除錯會話", "第二欄應是標題");
		var Time = DateTimeOffset
			.FromUnixTimeMilliseconds(Ms)
			.ToLocalTime()
			.ToString("yyyy-MM-dd HH:mm:ss");
		T(Parts[2] == Time, $"第三欄應是本地時間，實際 '{Parts[2]}'");

		// 沒有標題時給佔位，欄位不會少。
		var NoTitle = HeadlessOutput.MkListLine(new SessMeta { Id = "X", Title = "", UpdatedAt = Ms });
		T(NoTitle.Contains("(無標題)", StringComparison.Ordinal), "空標題應有佔位");
		return NIL;
	}
}
