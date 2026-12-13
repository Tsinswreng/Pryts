namespace Pryts.Biz.Agent.Tools;

using System.Text;
using System.Text.RegularExpressions;

// 實現文件：只放 GlobPattern 的函數實現，聲明見 GlobPattern.cs。
public sealed partial class GlobPattern {
	public static partial GlobPattern? TryCreate(str Pattern, out str? Err) {
		Err = null;

		// 1: 正規化。模型在 Windows 上可能給反斜槓，統一成 `/` 再編譯。
		var Pat = Pattern.Replace('\\', '/').Trim();
		while (Pat.StartsWith("./", StringComparison.Ordinal)) {
			Pat = Pat[2..];
		}
		if (Pat.StartsWith('/')) {
			Pat = Pat[1..];
		}
		if (Pat.Length == 0) {
			Err = "Argument `pattern` must not be empty.";
			return null;
		}

		// 2: 無分隔符的模式只比檔名；有分隔符則相對根目錄錨定。
		var MatchBasename = !Pat.Contains('/');

		var Sb = new StringBuilder("^");
		for (i32 i = 0; i < Pat.Length; i++) {
			var C = Pat[i];
			switch (C) {
				case '*':
					// `**` 跨層；若後面緊跟 `/`，連那一層分隔符也一起可選，
					// 這樣 `**/*.cs` 才能匹配根目錄下的 `a.cs`。
					if (i + 1 < Pat.Length && Pat[i + 1] == '*') {
						i++;
						if (i + 1 < Pat.Length && Pat[i + 1] == '/') {
							i++;
							Sb.Append("(?:.*/)?");
						} else {
							Sb.Append(".*");
						}
					} else {
						Sb.Append("[^/]*");
					}
					break;
				case '?':
					Sb.Append("[^/]");
					break;
				case '[': {
					var End = Pat.IndexOf(']', i + 1);
					if (End < 0) {
						// 未閉合：當字面量 `[`，不要讓整個模式失效。
						Sb.Append("\\[");
						break;
					}
					var Cls = Pat[(i + 1)..End];
					if (Cls.StartsWith('!')) {
						Cls = "^" + Cls[1..];
					}
					// 字符類內的反斜槓不當轉義；`]` 已在上面排除。
					Sb.Append('[').Append(Cls.Replace("\\", "\\\\")).Append(']');
					i = End;
					break;
				}
				default:
					Sb.Append(Regex.Escape(C.ToString()));
					break;
			}
		}
		Sb.Append('$');

		var Opt = RegexOptions.CultureInvariant;
		if (OperatingSystem.IsWindows()) {
			Opt |= RegexOptions.IgnoreCase;
		}

		try {
			return new GlobPattern {
				_Regex = new Regex(Sb.ToString(), Opt),
				_MatchBasename = MatchBasename,
			};
		} catch (ArgumentException ex) {
			Err = $"Invalid glob pattern `{Pattern}`: {ex.Message}";
			return null;
		}
	}

	public partial bool IsMatch(str Rel) {
		if (_Regex is null) {
			return false;
		}
		if (!_MatchBasename) {
			return _Regex.IsMatch(Rel);
		}
		var Slash = Rel.LastIndexOf('/');
		var Name = Slash >= 0 ? Rel[(Slash + 1)..] : Rel;
		return _Regex.IsMatch(Name);
	}
}
