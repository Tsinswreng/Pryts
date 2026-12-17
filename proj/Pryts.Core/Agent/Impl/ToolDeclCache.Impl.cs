namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 ToolDeclCache 的函數實現，聲明見 ToolDeclCache.cs。

public partial class ToolDeclCache {
	public partial ToolDeclCache(IToolRegistry Tools) {
		this.Tools = Tools;
	}

	public partial IList<ToolDef> GetDecls(ModelCap? Cap) {
		// 1: 快取鍵由兩件事組成: 註冊表版本（集合變了）＋能力過濾標記（同一模型每步能力相同）。
		var AllowTools = Cap?.SupportsTools != false;
		var Key = $"{Tools.Version}|tools={AllowTools}";
		// 2: GetOrAdd 保證併發下也只建一份; 鍵命中時零分配。
		return Cache.GetOrAdd(Key, _ => {
			// 能力未知（null）或支援工具: 全量; 否則空清單（不附工具聲明）。
			if (!AllowTools) {
				return [];
			}
			var R = new List<ToolDef>(Tools.All.Count);
			foreach (var Tool in Tools.All) {
				R.Add(Tool.Def);
			}
			return (IList<ToolDef>)R;
		});
	}

	public partial void Clear() {
		// 快取條目是不可變清單, 清空不會讓還在用的呼叫端拿到半截資料。
		Cache.Clear();
	}
}
