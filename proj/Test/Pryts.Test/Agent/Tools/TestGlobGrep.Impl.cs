namespace Pryts.Test.Agent.Tools;

using System.Text;
using Pryts.Biz.Agent.Tools;
using Tsinswreng.CsTreeTest;

// 實現文件：只放找檔與搜內容兩類用例的實現，聲明見 TestGlobGrep.cs。
public partial class TestTools {
	public partial void RegisterGlobGrep() {
		this.AddTestCase(nameof(Glob_DoubleStarAndSkipDirs), Glob_DoubleStarAndSkipDirs!);
		this.AddTestCase(nameof(Glob_AnchoredPattern_DoesNotCrossSegments), Glob_AnchoredPattern_DoesNotCrossSegments!);
		this.AddTestCase(nameof(Glob_Limit_ReportsTruncation), Glob_Limit_ReportsTruncation!);
		this.AddTestCase(nameof(Grep_ReturnsFileLineContent), Grep_ReturnsFileLineContent!);
		this.AddTestCase(nameof(Grep_IgnoreCase_MatchesCaseInsensitively), Grep_IgnoreCase_MatchesCaseInsensitively!);
		this.AddTestCase(nameof(Grep_GlobFilter_LimitsFiles), Grep_GlobFilter_LimitsFiles!);
		this.AddTestCase(nameof(Grep_InvalidRegex_ReturnsError), Grep_InvalidRegex_ReturnsError!);
		this.AddTestCase(nameof(Grep_SkipsBinaryFiles), Grep_SkipsBinaryFiles!);
		this.AddTestCase(nameof(Grep_MaxResults_ReportsTruncation), Grep_MaxResults_ReportsTruncation!);
	}

	[Doc("在臨時目錄下造一組檔案；回傳根目錄。")]
	static str MkTree(TempDir Tmp) {
		Directory.CreateDirectory(Tmp.P("sub/deep"));
		Directory.CreateDirectory(Tmp.P("bin"));
		Directory.CreateDirectory(Tmp.P("obj"));
		Directory.CreateDirectory(Tmp.P(".git"));
		System.IO.File.WriteAllText(Tmp.P("a.cs"), "needle\n");
		System.IO.File.WriteAllText(Tmp.P("sub/b.cs"), "needle\n");
		System.IO.File.WriteAllText(Tmp.P("sub/deep/f.cs"), "needle\n");
		System.IO.File.WriteAllText(Tmp.P("bin/c.cs"), "needle\n");
		System.IO.File.WriteAllText(Tmp.P("obj/d.cs"), "needle\n");
		System.IO.File.WriteAllText(Tmp.P(".git/e.cs"), "needle\n");
		System.IO.File.WriteAllText(Tmp.P("plain.txt"), "needle\n");
		return Tmp.Path;
	}

	public partial async Task<nil> Glob_DoubleStarAndSkipDirs(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Root = MkTree(Tmp);

		var Out = await ToolTestKit.Run(new GlobTool(), ToolTestKit.J(("pattern", "*.cs")), Root);

		T(!Out.IsError, $"找檔不該失敗：{Out.Content}");
		T(Out.Content.Contains("a.cs\n"), $"應含 a.cs，實際：{Out.Content}");
		T(Out.Content.Contains("sub/b.cs\n"), $"應含 sub/b.cs，實際：{Out.Content}");
		T(Out.Content.Contains("sub/deep/f.cs\n"), $"應含 sub/deep/f.cs，實際：{Out.Content}");
		T(!Out.Content.Contains("bin/"), "不該進 bin");
		T(!Out.Content.Contains("obj/"), "不該進 obj");
		T(!Out.Content.Contains(".git/"), "不該進 .git");
		T(!Out.Content.Contains("plain.txt"), "不該含不符合模式的檔");
		return NIL;
	}

	public partial async Task<nil> Glob_AnchoredPattern_DoesNotCrossSegments(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Root = MkTree(Tmp);

		var Out = await ToolTestKit.Run(new GlobTool(), ToolTestKit.J(("pattern", "sub/*.cs")), Root);

		T(!Out.IsError, $"找檔不該失敗：{Out.Content}");
		T(Out.Content.Contains("sub/b.cs\n"), $"應含 sub/b.cs，實際：{Out.Content}");
		T(!Out.Content.Contains("sub/deep/f.cs"), "單層 `*` 不該跨目錄");
		return NIL;
	}

	public partial async Task<nil> Glob_Limit_ReportsTruncation(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Root = MkTree(Tmp);

		var Out = await ToolTestKit.Run(
			new GlobTool()
			,ToolTestKit.J(("pattern", "*.cs"), ("limit", 1))
			,Root
		);

		T(!Out.IsError, $"找檔不該失敗：{Out.Content}");
		T(ToolTestKit.CountContentLines(Out.Content) == 1, $"應只回 1 筆，實際：{Out.Content}");
		T(Out.Content.Contains("[truncated: showing 1 of 3"), $"應說明截斷，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Grep_ReturnsFileLineContent(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "one\ntwo needle\nthree\nneedle four\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(new GrepTool(), ToolTestKit.J(("pattern", "needle")), Tmp.Path);

		T(!Out.IsError, $"搜尋不該失敗：{Out.Content}");
		T(Out.Content.Contains("a.txt:2:two needle"), $"應含第 2 行，實際：{Out.Content}");
		T(Out.Content.Contains("a.txt:4:needle four"), $"應含第 4 行，實際：{Out.Content}");
		T(!Out.Content.Contains("one"), "不該含未命中的行");
		return NIL;
	}

	public partial async Task<nil> Grep_IgnoreCase_MatchesCaseInsensitively(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		await System.IO.File.WriteAllTextAsync(Tmp.P("a.txt"), "NEEDLE\n", CancellationToken.None);

		var CaseSensitive = await ToolTestKit.Run(new GrepTool(), ToolTestKit.J(("pattern", "needle")), Tmp.Path);
		T(CaseSensitive.Content.Contains("No matches"), $"預設應區分大小寫，實際：{CaseSensitive.Content}");

		var Ignored = await ToolTestKit.Run(
			new GrepTool()
			,ToolTestKit.J(("pattern", "needle"), ("ignoreCase", true))
			,Tmp.Path
		);
		T(!Ignored.IsError, $"搜尋不該失敗：{Ignored.Content}");
		T(Ignored.Content.Contains("a.txt:1:NEEDLE"), $"ignoreCase 應命中，實際：{Ignored.Content}");
		return NIL;
	}

	public partial async Task<nil> Grep_GlobFilter_LimitsFiles(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		await System.IO.File.WriteAllTextAsync(Tmp.P("a.cs"), "needle\n", CancellationToken.None);
		await System.IO.File.WriteAllTextAsync(Tmp.P("b.txt"), "needle\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new GrepTool()
			,ToolTestKit.J(("pattern", "needle"), ("glob", "*.cs"))
			,Tmp.Path
		);

		T(!Out.IsError, $"搜尋不該失敗：{Out.Content}");
		T(Out.Content.Contains("a.cs:1:needle"), $"應命中 a.cs，實際：{Out.Content}");
		T(!Out.Content.Contains("b.txt"), "glob 過濾器應排除 b.txt");
		return NIL;
	}

	public partial async Task<nil> Grep_InvalidRegex_ReturnsError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();

		var Out = await ToolTestKit.Run(new GrepTool(), ToolTestKit.J(("pattern", "[")), Tmp.Path);

		T(Out.IsError, "非法正則應為錯誤");
		T(Out.Content.Contains("Invalid regular expression"), $"應說明正則非法，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Grep_SkipsBinaryFiles(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		await System.IO.File.WriteAllBytesAsync(Tmp.P("bin.dat"), [(byte)'n', (byte)'e', 0, (byte)'e'], CancellationToken.None);

		var Out = await ToolTestKit.Run(new GrepTool(), ToolTestKit.J(("pattern", "ne")), Tmp.Path);

		T(!Out.IsError, $"搜尋不該失敗：{Out.Content}");
		T(Out.Content.Contains("No matches"), $"二進位檔應被跳過，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Grep_MaxResults_ReportsTruncation(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Sb = new StringBuilder();
		for (var i = 0; i < 5; i++) {
			Sb.Append("needle\n");
		}
		await System.IO.File.WriteAllTextAsync(Tmp.P("a.txt"), Sb.ToString(), CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new GrepTool()
			,ToolTestKit.J(("pattern", "needle"), ("maxResults", 2))
			,Tmp.Path
		);

		T(!Out.IsError, $"搜尋不該失敗：{Out.Content}");
		T(ToolTestKit.CountContentLines(Out.Content) == 2, $"應只回 2 筆，實際：{Out.Content}");
		T(Out.Content.Contains("[truncated: stopped at maxResults=2"), $"應說明截斷，實際：{Out.Content}");
		return NIL;
	}
}
