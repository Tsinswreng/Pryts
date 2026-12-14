namespace Pryts.Biz.Agent.Tools;

using System.Text;
using System.Text.RegularExpressions;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 GrepTool 的函數實現，聲明見 GrepTool.cs。
public partial class GrepTool {
	[Doc("正則匹配的時限；超過視為模式本身失控（災難性回溯）。")]
	static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("pattern", out var Pattern, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (!A.TryGetOptStr("path", out var RawPath, out var E2)) {
			return ToolOuts.Err(E2!);
		}
		if (!A.TryGetOptStr("glob", out var RawGlob, out var E3)) {
			return ToolOuts.Err(E3!);
		}
		if (!A.TryGetBool("ignoreCase", false, out var IgnoreCase, out var E4)) {
			return ToolOuts.Err(E4!);
		}
		if (!A.TryGetI64("maxResults", DefaultMaxResults, out var MaxResults, out var E5)) {
			return ToolOuts.Err(E5!);
		}
		if (MaxResults < 1) {
			return ToolOuts.Err("Argument `maxResults` must be >= 1.");
		}
		MaxResults = Math.Min(MaxResults, MaxResultsCap);

		// 2: 編譯正則與可選的檔名過濾器。兩者都在碰檔案系統之前驗完。
		Regex Rx;
		try {
			var Opt = RegexOptions.CultureInvariant;
			if (IgnoreCase) {
				Opt |= RegexOptions.IgnoreCase;
			}
			Rx = new Regex(Pattern, Opt, RegexTimeout);
		} catch (ArgumentException ex) {
			return ToolOuts.Err($"Invalid regular expression `{Pattern}`: {ex.Message}");
		}

		GlobPattern? Glob = null;
		if (!string.IsNullOrWhiteSpace(RawGlob)) {
			Glob = GlobPattern.TryCreate(RawGlob, out var GErr);
			if (Glob is null) {
				return ToolOuts.Err(GErr!);
			}
		}

		// 3: 解析搜尋範圍。`path` 可以是檔案或目錄。
		if (!ToolPath.TryResolveInCwd(
			RawPath ?? "."
			,Ctx.Cwd
			,Spill?.SessionsRoot
			,out var Base
			,out var PErr
		)) {
			return ToolOuts.Err(PErr!);
		}
		var IsSingleFile = File.Exists(Base);
		if (!IsSingleFile && !Directory.Exists(Base)) {
			return ToolOuts.Err($"Path not found: {Base}");
		}

		// 4: 收集全部命中。超過上限時仍要繼續掃完，才能把「完整結果」落檔；
		//    不能像以前一樣一到上限就停，否則 spill 出來的只是被截斷的那一份。
		var Hits = new List<Hit>();
		// 顯示只取前 N 筆, 但 spill 需要多一點完整命中, 故收集上限放寬到 N 的十倍;
		// 仍設硬上限, 避免寬鬆正則把整棵樹的命中都留在記憶體。
		var CollectCap = (i32)Math.Min(Math.Max((i32)MaxResults * 10, 1000), 5000);
		var LimitReached = false;
		if (IsSingleFile) {
			var Name = System.IO.Path.GetFileName(Base);
			if (Glob is null || Glob.IsMatch(Name)) {
				var Err = await ScanFile(Base, DisplayPath(Ctx.Cwd, Base), Rx, Hits, CollectCap, Ct);
				if (Err is not null) {
					return ToolOuts.Err(Err);
				}
				LimitReached = Hits.Count >= (i32)MaxResults;
			}
		} else {
			foreach (var F in FileWalk.Enumerate(Base)) {
				if (Glob is not null && !Glob.IsMatch(F.Rel)) {
					continue;
				}
				var Err = await ScanFile(F.Full, DisplayPath(Ctx.Cwd, F.Full), Rx, Hits, CollectCap, Ct);
				if (Err is not null) {
					return ToolOuts.Err(Err);
				}
				if (Hits.Count >= (i32)MaxResults) {
					LimitReached = true;
				}
				if (Hits.Count >= CollectCap) {
					break;
				}
			}
		}

		// 5: 排序後輸出。先按檔名再按行號，模型讀起來是連貫的。
		Hits.Sort((X, Y) => {
			var C = string.CompareOrdinal(X.File, Y.File);
			return C != 0 ? C : X.Line.CompareTo(Y.Line);
		});

		if (Hits.Count == 0) {
			return ToolOuts.Ok($"No matches for pattern `{Pattern}` under {Base}.");
		}

		var Sb = new StringBuilder();
		var Take = (i32)Math.Min(MaxResults, Hits.Count);
		for (var i = 0; i < Take; i++) {
			var H = Hits[i];
			Sb.Append(H.File).Append(':').Append(H.Line).Append(':').Append(H.Text).Append('\n');
		}
		if (LimitReached || Hits.Count > Take) {
			Sb.Append(
				$"[truncated: stopped at maxResults={MaxResults}; narrow `path`/`glob` or raise `maxResults` (hard cap {MaxResultsCap})]\n"
			);

			// 截斷時把完整命中清單落檔；模型可用 read 讀回。
			if (Spill is not null) {
				var FullText = new StringBuilder();
				foreach (var H in Hits) {
					FullText.Append(H.File).Append(':').Append(H.Line).Append(':').Append(H.Text).Append('\n');
				}
				var R = await Spill.SpillAsync(Ctx.SessId, FullText.ToString(), Ct);
				Sb.Append(R.Ok
					? SvcSpill.MkNotice(R) + "\n"
					: $"[spill failed: {R.Error}]\n");
			}
		}
		return ToolOuts.Ok(Sb.ToString());
	}

	[Doc("掃描單一檔案，把命中追加到 `Hits`；回傳非 null 表示應該中止整次搜尋（正則超時）。")]
	static async Task<str?> ScanFile(
		str Full
		,str Display
		,Regex Rx
		,List<Hit> Hits
		,i32 MaxHits
		,CT Ct
	) {
		// 1: 先看大小。取不到大小（競態刪除）就當作跳過。
		try {
			var Info = new FileInfo(Full);
			if (!Info.Exists || Info.Length > MaxFileBytes) {
				return null;
			}
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return null;
		}

		try {
			await using var Fs = new FileStream(
				Full
				,FileMode.Open
				,FileAccess.Read
				,FileShare.ReadWrite | FileShare.Delete
				,bufferSize: 8192
				,FileOptions.Asynchronous | FileOptions.SequentialScan
			);

			// 2: 二進位偵測。只看開頭 8 KiB，足以涵蓋大多數二進位格式的魔數區。
			var Head = new byte[8192];
			var HeadLen = await Fs.ReadAsync(Head.AsMemory(), Ct);
			if (Array.IndexOf(Head, (byte)0, 0, HeadLen) >= 0) {
				return null;
			}
			Fs.Position = 0;

			// 3: 逐行匹配。
			using var Reader = new StreamReader(
				Fs
				,new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
				,detectEncodingFromByteOrderMarks: true
				,bufferSize: 8192
				,leaveOpen: false
			);
			i64 LineNo = 0;
			while (true) {
				var Line = await Reader.ReadLineAsync(Ct);
				if (Line is null) {
					break;
				}
				LineNo++;
				if (!Rx.IsMatch(Line)) {
					continue;
				}
				Hits.Add(new Hit {
					File = Display,
					Line = LineNo,
					Text = ToolOuts.TruncateLine(Line, MaxLineChars),
				});
				// 達到上限就停: 掃完整棵樹只為了湊 spill 的完整清單, 對大倉庫是純浪費;
				// spill 的内容以本次實際掃到的為準, 訊息裡已標明 truncated。
				if (Hits.Count >= MaxHits) {
					return null;
				}
			}
			return null;
		} catch (RegexMatchTimeoutException) {
			return $"Regular expression `{Rx}` timed out after {RegexTimeout.TotalSeconds:0.#}s while scanning {Full}. "
				+ "Simplify the pattern or narrow the search range.";
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			// 單一檔案讀不到不該讓整次搜尋失敗；跳過，讓其他檔案照常回報。
			return null;
		}
	}

	[Doc("把絕對路徑轉成相對會話工作目錄的顯示路徑，分隔符統一為 `/`。")]
	static str DisplayPath(str Cwd, str Full) {
		return System.IO.Path.GetRelativePath(Cwd, Full).Replace('\\', '/');
	}
}
