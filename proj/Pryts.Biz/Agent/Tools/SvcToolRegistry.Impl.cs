namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Tools;

// 實現文件：只放 SvcToolRegistry 的函數實現，聲明見 SvcToolRegistry.cs。
public partial class SvcToolRegistry {
	public partial SvcToolRegistry(IEnumerable<ITool> Tools) {
		// 1: 先物化，避免同一個延遲序列被列舉兩次（第二次可能已經不同）。
		var List = Tools.ToList();

		// 2: 檢查重名。用 Ordinal 比較，與 Find 的語義一致。
		var Seen = new HashSet<str>(StringComparer.Ordinal);
		foreach (var Tool in List) {
			if (!Seen.Add(Tool.Def.Name)) {
				throw new ArgumentException(
					$"Duplicate tool name `{Tool.Def.Name}`. Tool names must be unique.",
					nameof(Tools)
				);
			}
		}

		All = List;
	}

	public partial ITool? Find(str Name) {
		foreach (var Tool in All) {
			if (string.Equals(Tool.Def.Name, Name, StringComparison.Ordinal)) {
				return Tool;
			}
		}
		return null;
	}
}
