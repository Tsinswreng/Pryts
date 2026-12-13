namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 GlobTool 的函數實現，聲明見 GlobTool.cs。
public partial class GlobTool {
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return Task.FromResult(ToolOuts.Err(ArgErr!));
		}
		if (!A.TryGetStr("pattern", out var Pattern, out var E1)) {
			return Task.FromResult(ToolOuts.Err(E1!));
		}
		if (!A.TryGetOptStr("path", out var RawPath, out var E2)) {
			return Task.FromResult(ToolOuts.Err(E2!));
		}
		if (!A.TryGetI64("limit", DefaultLimit, out var Limit, out var E3)) {
			return Task.FromResult(ToolOuts.Err(E3!));
		}
		if (Limit < 1) {
			return Task.FromResult(ToolOuts.Err("Argument `limit` must be >= 1."));
		}
		Limit = Math.Min(Limit, MaxLimit);

		// 2: 編譯 glob。模式錯誤在進檔案系統之前就回報。
		var Glob = GlobPattern.TryCreate(Pattern, out var GErr);
		if (Glob is null) {
			return Task.FromResult(ToolOuts.Err(GErr!));
		}

		// 3: 解析搜尋根。`path` 只接受目錄；給檔案時提示改用 read 或 grep。
		if (!ToolPath.TryResolveInCwd(RawPath ?? ".", Ctx.Cwd, out var Base, out var PErr)) {
			return Task.FromResult(ToolOuts.Err(PErr!));
		}
		if (File.Exists(Base)) {
			return Task.FromResult(ToolOuts.Err(
				$"Argument `path` must be a directory, but it is a file: {Base}. "
				+ "Use `read` to read a file, or `grep` to search inside it."
			));
		}
		if (!Directory.Exists(Base)) {
			return Task.FromResult(ToolOuts.Err($"Directory not found: {Base}"));
		}

		// 4: 先收全部匹配再排序取前 N 筆。先取前 N 再排會讓「排序後的前 N」與「前 N 的排序」不一致。
		var Matches = new List<str>();
		foreach (var F in FileWalk.Enumerate(Base)) {
			if (!Glob.IsMatch(F.Rel)) {
				continue;
			}
			Matches.Add(F.Rel);
		}
		Matches.Sort(StringComparer.Ordinal);

		if (Matches.Count == 0) {
			return Task.FromResult(ToolOuts.Ok(
				$"No files matched pattern `{Pattern}` under {Base}."
			));
		}

		// 5: 組輸出。數量超過上限時仍回前 N 筆，並在末尾說明。
		var Take = (i32)Math.Min(Limit, Matches.Count);
		var Sb = new StringBuilder();
		for (var i = 0; i < Take; i++) {
			Sb.Append(Matches[i]).Append('\n');
		}
		if (Matches.Count > Take) {
			Sb.Append($"[truncated: showing {Take} of {Matches.Count} match(es); narrow `path` or `pattern` to see more]\n");
		}
		return Task.FromResult(ToolOuts.Ok(Sb.ToString()));
	}
}
