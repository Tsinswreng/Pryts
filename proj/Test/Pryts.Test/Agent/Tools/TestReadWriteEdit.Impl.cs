namespace Pryts.Test.Agent.Tools;

using System.IO;
using System.Text;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Agent;
using Tsinswreng.CsTreeTest;

// 實現文件：只放讀寫改三類用例的實現，聲明見 TestReadWriteEdit.cs。
public partial class TestTools {
	public partial void RegisterReadWriteEdit() {
		this.AddTestCase(nameof(Read_OffsetAndLimit_ReturnsNumberedRange), Read_OffsetAndLimit_ReturnsNumberedRange!);
		this.AddTestCase(nameof(Read_MissingFile_ReturnsError), Read_MissingFile_ReturnsError!);
		this.AddTestCase(nameof(Read_BinaryFile_ReturnsError), Read_BinaryFile_ReturnsError!);
		this.AddTestCase(nameof(Read_BadArgs_ReturnsClearError), Read_BadArgs_ReturnsClearError!);
		this.AddTestCase(nameof(Read_LineCap_TruncatesAt2000), Read_LineCap_TruncatesAt2000!);
		this.AddTestCase(nameof(Write_CreatesParentDirectories), Write_CreatesParentDirectories!);
		this.AddTestCase(nameof(Write_ReadOnly_Rejected), Write_ReadOnly_Rejected!);
		this.AddTestCase(nameof(Edit_UniqueMatch_Replaces), Edit_UniqueMatch_Replaces!);
		this.AddTestCase(nameof(Edit_NoMatch_ReportsZero), Edit_NoMatch_ReportsZero!);
		this.AddTestCase(nameof(Edit_MultipleMatches_RejectedAndUnchanged), Edit_MultipleMatches_RejectedAndUnchanged!);
		this.AddTestCase(nameof(Edit_ReplaceAll_ReplacesEveryMatch), Edit_ReplaceAll_ReplacesEveryMatch!);
		this.AddTestCase(nameof(Edit_CrlfFile_PreservesCrlf), Edit_CrlfFile_PreservesCrlf!);
		this.AddTestCase(nameof(Edit_MixedNewlines_PreservesUntouchedRegions), Edit_MixedNewlines_PreservesUntouchedRegions!);
		this.AddTestCase(nameof(Read_OversizeFile_RejectedWithHint), Read_OversizeFile_RejectedWithHint!);
		this.AddTestCase(nameof(Read_OutsideCwd_Rejected), Read_OutsideCwd_Rejected!);
	}

	public partial async Task<nil> Read_OffsetAndLimit_ReturnsNumberedRange(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "line1\nline2\nline3\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(new ReadFileTool(), ToolTestKit.J(("path", File), ("offset", 2), ("limit", 1)), Tmp.Path);

		T(!Out.IsError, $"讀取不該失敗：{Out.Content}");
		T(Out.Content.Contains("     2\tline2"), $"應含第 2 行與行號，實際：{Out.Content}");
		T(!Out.Content.Contains("line1"), "不該回傳 offset 之前的行");
		T(!Out.Content.Contains("line3"), "不該回傳 limit 之後的行");
		return NIL;
	}

	public partial async Task<nil> Read_MissingFile_ReturnsError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();

		var Out = await ToolTestKit.Run(new ReadFileTool(), ToolTestKit.J(("path", Tmp.P("nope.txt"))), Tmp.Path);

		T(Out.IsError, "不存在的檔案應為錯誤");
		T(Out.Content.Contains("File not found"), $"錯誤訊息應說明找不到，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Read_BinaryFile_ReturnsError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("bin.dat");
		await System.IO.File.WriteAllBytesAsync(File, [(byte)'A', 0, (byte)'B'], CancellationToken.None);

		var Out = await ToolTestKit.Run(new ReadFileTool(), ToolTestKit.J(("path", File)), Tmp.Path);

		T(Out.IsError, "二進位檔應被拒絕");
		T(Out.Content.Contains("binary", StringComparison.OrdinalIgnoreCase), $"訊息應說明是二進位，實際：{Out.Content}");
		T(Out.Content.Contains("NUL"), $"訊息應說明含 NUL，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Read_BadArgs_ReturnsClearError(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Reader = new ReadFileTool();

		var WrongType = await ToolTestKit.Run(Reader, ToolTestKit.J(("path", 123)), Tmp.Path);
		T(WrongType.IsError, "path 型別錯應為錯誤");
		T(WrongType.Content.Contains("must be a string"), $"應說明型別，實際：{WrongType.Content}");

		var Missing = await ToolTestKit.Run(Reader, "{}", Tmp.Path);
		T(Missing.IsError, "缺 path 應為錯誤");
		T(Missing.Content.Contains("Missing required argument `path`"), $"應說明缺參數，實際：{Missing.Content}");

		var BadJson = await ToolTestKit.Run(Reader, "{", Tmp.Path);
		T(BadJson.IsError, "非法 JSON 應為錯誤");
		T(BadJson.Content.Contains("not valid JSON"), $"應說明 JSON 不合法，實際：{BadJson.Content}");
		return NIL;
	}

	public partial async Task<nil> Read_LineCap_TruncatesAt2000(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("many.txt");
		var Sb = new StringBuilder();
		for (var i = 1; i <= 2500; i++) {
			Sb.Append("line").Append(i).Append('\n');
		}
		await System.IO.File.WriteAllTextAsync(File, Sb.ToString(), CancellationToken.None);

		var Out = await ToolTestKit.Run(new ReadFileTool(), ToolTestKit.J(("path", File)), Tmp.Path);

		T(!Out.IsError, $"讀取不該失敗：{Out.Content}");
		T(ToolTestKit.CountContentLines(Out.Content) == ReadFileTool.DefaultLimit,
			$"應只回 {ReadFileTool.DefaultLimit} 行，實際 {ToolTestKit.CountContentLines(Out.Content)}");
		T(Out.Content.Contains("use offset=2001"), $"應提示下一個 offset，實際末尾：{Out.Content[^120..]}");
		return NIL;
	}

	public partial async Task<nil> Write_CreatesParentDirectories(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a/b/c.txt");

		var Out = await ToolTestKit.Run(
			new WriteFileTool()
			,ToolTestKit.J(("path", File), ("content", "hello"))
			,Tmp.Path
		);

		T(!Out.IsError, $"寫檔不該失敗：{Out.Content}");
		T(System.IO.File.Exists(File), "檔案應已建立");
		T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "hello", "內容應原樣寫入");
		return NIL;
	}

	public partial async Task<nil> Write_ReadOnly_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("x.txt");

		var Out = await ToolTestKit.Run(
			new WriteFileTool()
			,ToolTestKit.J(("path", File), ("content", "hello"))
			,Tmp.Path
			,EPermMode.ReadOnly
		);

		T(Out.IsError, "只讀模式寫檔應被拒絕");
		T(Out.Content.Contains("ReadOnly"), $"應說明當前模式，實際：{Out.Content}");
		T(!System.IO.File.Exists(File), "被拒絕時不該留下檔案");
		return NIL;
	}

	public partial async Task<nil> Edit_UniqueMatch_Replaces(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "alpha\nbeta\ngamma\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "beta"), ("new", "BETA"))
			,Tmp.Path
		);

		T(!Out.IsError, $"改檔不該失敗：{Out.Content}");
		T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "alpha\nBETA\ngamma\n", "應只替換匹配處");
		return NIL;
	}

	public partial async Task<nil> Edit_NoMatch_ReportsZero(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "alpha\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "zzz"), ("new", "x"))
			,Tmp.Path
		);

		T(Out.IsError, "零匹配應為錯誤");
		T(Out.Content.Contains("0 occurrences"), $"應報匹配次數，實際：{Out.Content}");
		T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "alpha\n", "失敗時檔案不得改動");
		return NIL;
	}

	public partial async Task<nil> Edit_MultipleMatches_RejectedAndUnchanged(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "foo foo\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "foo"), ("new", "bar"))
			,Tmp.Path
		);

		T(Out.IsError, "多次匹配且未開 replaceAll 應為錯誤");
		T(Out.Content.Contains("matches 2 times"), $"應報匹配次數，實際：{Out.Content}");
		T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "foo foo\n", "失敗時檔案不得改動");
		return NIL;
	}

	public partial async Task<nil> Edit_ReplaceAll_ReplacesEveryMatch(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "foo foo\n", CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "foo"), ("new", "bar"), ("replaceAll", true))
			,Tmp.Path
		);

		T(!Out.IsError, $"replaceAll 不該失敗：{Out.Content}");
		T(await System.IO.File.ReadAllTextAsync(File, CancellationToken.None) == "bar bar\n", "應替換全部匹配");
		return NIL;
	}

	public partial async Task<nil> Read_OutsideCwd_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var Outside = System.IO.Path.Combine(Tmp.Path, "..", "outside.txt");

		var Out = await ToolTestKit.Run(
			new ReadFileTool()
			,ToolTestKit.J(("path", Outside))
			,Tmp.Path
		);

		T(Out.IsError, "工作目錄外的路徑應被拒絕");
		T(Out.Content.Contains("outside the session working directory"), $"應說明圍籬，實際：{Out.Content}");
		return NIL;
	}

	public partial async Task<nil> Edit_CrlfFile_PreservesCrlf(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("a.txt");
		await System.IO.File.WriteAllTextAsync(File, "a\r\nb\r\nc\r\n", CancellationToken.None);

		// old/new 都用 LF，工具應對齊檔案的 CRLF 再匹配與寫回。
		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "a\nb"), ("new", "x\ny"))
			,Tmp.Path
		);

		T(!Out.IsError, $"CRLF 改檔不該失敗：{Out.Content}");
		var Text = await System.IO.File.ReadAllTextAsync(File, CancellationToken.None);
		T(Text == "x\r\ny\r\nc\r\n", $"應保留 CRLF，實際：{Text.Replace("\r", "\\r").Replace("\n", "\\n")}");
		return NIL;
	}

	// 功-8: 混合換行檔只對齊被替換片段, 未觸碰區域位元組原樣保留。
	public partial async Task<nil> Edit_MixedNewlines_PreservesUntouchedRegions(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("mixed.txt");
		// 前段 LF、中段 CRLF、後段 LF——替換中段的片段, 前後段的換行必須原樣。
		var Before = "one\ntwo\n";
		var Middle = "alpha\r\nbeta\r\n";
		var After = "three\nfour\n";
		await System.IO.File.WriteAllTextAsync(File, Before + Middle + After, new UTF8Encoding(false), CancellationToken.None);

		var Out = await ToolTestKit.Run(
			new EditFileTool()
			,ToolTestKit.J(("path", File), ("old", "alpha\nbeta"), ("new", "ALPHA\nBETA"))
			,Tmp.Path
		);

		T(!Out.IsError, $"混合換行改檔不該失敗：{Out.Content}");
		var Text = await System.IO.File.ReadAllTextAsync(File, CancellationToken.None);
		// 被替換片段: 匹配處鄰近是 CRLF, 寫回也應是 CRLF。
		// 未觸碰區域: 前段仍純 LF、後段仍純 LF——整檔歸一(全變 CRLF)是錯的。
		var Expected = Before + "ALPHA\r\nBETA\r\n" + After;
		T(Text == Expected,
			$"未觸碰區域應原樣保留。預期：{Expected.Replace("\r", "\\r").Replace("\n", "\\n")}，"
			+ $"實際：{Text.Replace("\r", "\\r").Replace("\n", "\\n")}");
		return NIL;
	}

	// 效-1: 超過單檔上限(10 MiB)的檔案直接拒讀, 並指路 grep。
	public partial async Task<nil> Read_OversizeFile_RejectedWithHint(obj? O) {
		var T = Assert.IsTrue;
		using var Tmp = new TempDir();
		var File = Tmp.P("huge.txt");
		// 造一個剛超上限的檔案: 上限 10 MiB, 寫 10 MiB + 1 行。
		// 內容用重複字符避免壓縮成本; 逐段寫, 不在記憶體裏拼整個檔案。
		await using (var Fs = new FileStream(File, FileMode.Create, FileAccess.Write)) {
			var Chunk = new byte[64 * 1024];
			Array.Fill(Chunk, (byte)'x');
			var Written = 0L;
			while (Written < ReadFileTool.MaxFileBytes) {
				await Fs.WriteAsync(Chunk, CancellationToken.None);
				Written += Chunk.Length;
			}
			await Fs.WriteAsync("extra\n"u8.ToArray(), CancellationToken.None);
		}

		var Out = await ToolTestKit.Run(new ReadFileTool(), ToolTestKit.J(("path", File)), Tmp.Path);

		T(Out.IsError, "超上限檔案應被拒讀");
		T(Out.Content.Contains("grep", StringComparison.OrdinalIgnoreCase), $"應建議改用 grep，實際：{Out.Content}");
		T(Out.Content.Contains($"{ReadFileTool.MaxFileBytes}"), $"應說明上限值，實際：{Out.Content}");
		return NIL;
	}
}
