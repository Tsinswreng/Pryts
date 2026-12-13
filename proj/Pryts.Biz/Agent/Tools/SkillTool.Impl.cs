namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 SkillTool 的函數實現，聲明見 SkillTool.cs。
public partial class SkillTool {
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。`name` 與 `paths` 都是可選。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return Task.FromResult(ToolOuts.Err(ArgErr!));
		}
		if (!A.TryGetOptStr("name", out var Name, out var E1)) {
			return Task.FromResult(ToolOuts.Err(E1!));
		}
		if (!A.TryGetOptStrList("paths", out var RawPaths, out var E2)) {
			return Task.FromResult(ToolOuts.Err(E2!));
		}

		// 2: 解析技能根目錄。顯式 paths 優先；否則環境變數＋預設目錄。
		var Dirs = new List<str>();
		if (RawPaths.Count > 0) {
			foreach (var Raw in RawPaths) {
				if (!ToolPath.TryResolveInCwd(Raw, Ctx.Cwd, out var Full, out var PErr)) {
					return Task.FromResult(ToolOuts.Err(PErr!));
				}
				Dirs.Add(Full);
			}
		} else {
			var Env = Environment.GetEnvironmentVariable(EnvSkillDirs);
			if (!str.IsNullOrWhiteSpace(Env)) {
				foreach (var Raw in Env.Split(System.IO.Path.PathSeparator)) {
					if (str.IsNullOrWhiteSpace(Raw)) {
						continue;
					}
					if (!ToolPath.TryResolveInCwd(Raw.Trim().Trim('"'), Ctx.Cwd, out var Full, out var PErr)) {
						return Task.FromResult(ToolOuts.Err(PErr!));
					}
					Dirs.Add(Full);
				}
			}
			Dirs.Add(System.IO.Path.Combine(Ctx.Cwd, DefaultSkillsDir, DefaultSkillsSubDir));
		}

		// 3: 不帶名稱：列出清單。
		if (str.IsNullOrWhiteSpace(Name)) {
			var All = SkillCatalog.Scan(Dirs);
			if (All.Count == 0) {
				return Task.FromResult(ToolOuts.Err(
					$"No skills were found under: {string.Join(", ", Dirs)}. "
					+ "Each skill must be a directory containing SKILL.md."
				));
			}

			var Sb = new StringBuilder();
			Sb.Append($"Available skills ({All.Count}) under {string.Join(", ", Dirs)}:\n");
			foreach (var Entry in All) {
				Sb.Append("- ").Append(Entry.Name);
				if (!str.IsNullOrWhiteSpace(Entry.Description)) {
					Sb.Append(" — ").Append(ToolOuts.TruncateLine(Entry.Description, MaxDescriptionChars));
				}
				Sb.Append('\n');
			}
			return Task.FromResult(ToolOuts.Ok(Sb.ToString()));
		}

		// 4: 帶名稱：找不到就回錯並列出可用名稱，讓模型不必再猜。
		var Skill = SkillCatalog.Find(Dirs, Name);
		if (Skill is null) {
			var Available = SkillCatalog.Scan(Dirs).Select(One => One.Name).ToList();
			var Hint = Available.Count == 0
				? $"No skills were found under: {string.Join(", ", Dirs)}."
				: $"Available skills: {string.Join(", ", Available)}.";
			return Task.FromResult(ToolOuts.Err($"Skill `{Name}` was not found. {Hint}"));
		}

		// 5: 讀正文與同目錄檔案清單。正文過長時截斷，仍讓模型知道有東西沒顯示。
		str Body;
		try {
			Body = SkillCatalog.LoadBody(Skill);
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
			or System.Security.SecurityException
		) {
			return Task.FromResult(ToolOuts.Err($"Failed to read skill `{Skill.Name}`: {ex.Message}"));
		}

		var Files = SkillCatalog.ListOtherFiles(Skill);
		var Out = new StringBuilder();
		Out.Append("# Skill: ").Append(Skill.Name).Append('\n');
		Out.Append("Directory: ").Append(Skill.Dir).Append('\n');
		Out.Append("Description: ").Append(Skill.Description).Append("\n\n");
		if (Body.Length > MaxBodyChars) {
			Out.Append(Body.AsSpan(0, MaxBodyChars).ToString());
			Out.Append($"\n[truncated at {MaxBodyChars} characters; read {Skill.FilePath} for the rest]\n");
		} else {
			Out.Append(Body);
		}

		Out.Append("\n[other files in this skill directory]\n");
		if (Files.Count == 0) {
			Out.Append("(none)\n");
		} else {
			foreach (var One in Files) {
				Out.Append("- ").Append(One).Append('\n');
			}
		}
		return Task.FromResult(ToolOuts.Ok(Out.ToString()));
	}
}
