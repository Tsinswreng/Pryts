namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Tools;

// 實現文件：只放 SvcToolRegistry 的函數實現，聲明見 SvcToolRegistry.cs。
public partial class SvcToolRegistry {
	public partial SvcToolRegistry(IEnumerable<ITool> Tools) {
		// 1: 先物化，避免同一個延遲序列被列舉兩次（第二次可能已經不同）。
		var List = Tools.ToList();

		// 2: 檢查重名與建索引一次完成: Add 失敗即重名, 不必再養一個 HashSet。
		//    Ordinal 比較與 Find 的語義一致。
		foreach (var Tool in List) {
			try {
				ByName.Add(Tool.Def.Name, Tool);
			} catch (ArgumentException) {
				throw new ArgumentException(
					$"Duplicate tool name `{Tool.Def.Name}`. Tool names must be unique.",
					nameof(Tools)
				);
			}
		}

		All = List;
	}

	public partial ITool? Find(str Name) {
		// 1: 熱路徑: 純字典查找, 每輪的每個工具調用都走這裏。
		if (ByName.TryGetValue(Name, out var Tool)) {
			return Tool;
		}
		// 2: 冷路徑: 清單比索引長說明有人動態掛載了工具(MCP 宿主),
		//    重建索引後再查一次。重建只在掛載後的第一次 Find 發生。
		if (All.Count != ByName.Count) {
			Resync();
			return ByName.TryGetValue(Name, out Tool) ? Tool : null;
		}
		return null;
	}

	private partial void Resync() {
		ByName.Clear();
		foreach (var Tool in All) {
			try {
				ByName.Add(Tool.Def.Name, Tool);
			} catch (ArgumentException) {
				// 動態掛載階段的重名保留先掛者; 此時拋錯會讓整個宿主起不來, 不值得。
			}
		}
	}
}
