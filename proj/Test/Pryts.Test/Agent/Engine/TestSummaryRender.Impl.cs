//Impl: 聲明見 TestSummaryRender.cs。
namespace Pryts.Test.Agent.Engine;

using Pryts.Biz.Agent.Prompt;
using Pryts.Core.Llm;
using Tsinswreng.CsTreeTest;

public partial class TestAgentEngine {
	public partial void RegisterSummaryRender(){
		this.AddTestCase(nameof(Render_Long_KeepsHeadAndTail), Render_Long_KeepsHeadAndTail!);
		this.AddTestCase(nameof(Render_Short_Unchanged), Render_Short_Unchanged!);
		this.AddTestCase(nameof(Render_DoesNotSplitSurrogatePairs), Render_DoesNotSplitSurrogatePairs!);
	}

	public partial async Task<nil> Render_Long_KeepsHeadAndTail(obj? O){
		var T = Assert.IsTrue;
		var Msgs = new List<LlmMsg> {
			new() { Role = EMsgRole.User, Text = "HEAD-MARKER" },
			new() { Role = EMsgRole.Assistant, Text = new str('甲', 500) },
			new() { Role = EMsgRole.User, Text = "MID-MARKER " + new str('乙', 500) },
			new() { Role = EMsgRole.Assistant, Text = new str('丙', 500) },
			new() { Role = EMsgRole.User, Text = "TAIL-MARKER" },
		};

		var Text = SessEvProjector.RenderForSummary(Msgs, 600);

		T(Text.Contains("HEAD-MARKER", StringComparison.Ordinal), "開頭必須保留");
		T(Text.Contains("TAIL-MARKER", StringComparison.Ordinal), "結尾必須保留");
		T(Text.Contains("（中段因長度限制省略）", StringComparison.Ordinal), "應插入省略標記");
		T(!Text.Contains("MID-MARKER", StringComparison.Ordinal), "中段標記應被砍掉");
		T(Text.Length <= 600 + 40, $"截斷後長度應接近上限，實際 {Text.Length}");
		return NIL;
	}

	public partial async Task<nil> Render_DoesNotSplitSurrogatePairs(obj? O){
		var T = Assert.IsTrue;
		// 一個 emoji 佔兩個 char；切在奇數位置就會留下半個代理對。
		T(SessEvProjector.SafeHead("😀😀", 1).Length == 0, "頭部切點在代理對中間時應退到 0");
		T(SessEvProjector.SafeTail("😀😀", 1).Length == 0, "尾部切點在代理對中間時應退到 0");
		T(SessEvProjector.SafeHead("a😀", 2) == "a", "頭部應退到代理對之前");
		T(SessEvProjector.SafeTail("😀a", 2) == "a", "尾部應退到代理對之後");
		return NIL;
	}

	public partial async Task<nil> Render_Short_Unchanged(obj? O){
		var T = Assert.IsTrue;
		var Msgs = new List<LlmMsg> {
			new() { Role = EMsgRole.User, Text = "SHORT-ONE" },
			new() { Role = EMsgRole.Assistant, Text = "SHORT-TWO" },
		};

		var Text = SessEvProjector.RenderForSummary(Msgs, 10_000);

		T(Text.Contains("SHORT-ONE", StringComparison.Ordinal), "短內容應完整保留");
		T(Text.Contains("SHORT-TWO", StringComparison.Ordinal), "短內容應完整保留");
		T(!Text.Contains("省略", StringComparison.Ordinal), "未超限不該出現省略標記");
		return NIL;
	}
}
