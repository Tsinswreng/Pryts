//Impl: 聲明見 TestSummaryRender.cs。
namespace Pryts.Test.Agent.Engine;

using Pryts.Biz.Agent.Prompt;
using Pryts.Core.Llm;
using Tsinswreng.CsTreeTest;

public partial class TestAgentEngine {
	public partial void RegisterSummaryRender(){
		this.AddTestCase(nameof(Render_Long_KeepsHeadAndTail), Render_Long_KeepsHeadAndTail!);
		this.AddTestCase(nameof(Render_Short_Unchanged), Render_Short_Unchanged!);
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
