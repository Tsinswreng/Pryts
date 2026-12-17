namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(IToolRegistry)}} 的默認實現。

*工具由容器注入*：構造子收 {{nameof(IEnumerable<ITool>)}}，不在這裡 new 任何工具。
工具的清單屬於裝配階段（{{nameof(DiTools)}}），註冊表只負責查找，
兩件事分開之後，要換工具集合或加宿主自訂工具都不必改本類。

*查找用 Dictionary*: {{nameof(Find)}} 在每輪的每個工具調用上都會走一次,
是熱路徑; 構造時同步建一份名稱索引, 查找 O(1)。
{{nameof(All)}} 保留原始順序, 提示詞裡列工具時順序穩定。

*支援建構後掛載*: {{nameof(All)}} 是可變清單, MCP 宿主等會在運行期直接
`All.Add(...)`。{{nameof(Find)}} 發現清單比索引長時先重建索引再查——
動態掛載是冷路徑(啟動時一次), 重建的代價可忽略; 熱路徑仍是純字典查找。

*重名*：構造時就檢查並拋錯。重名在執行期只會表現為「模型調用的工具悄悄換了一個」，
那比啟動失敗更難查。動態掛載階段的重名保留先掛者(與建構語義一致), 不拋。
""")]
public partial class SvcToolRegistry : IToolRegistry {
	[Doc("全部已註冊的工具；順序即裝配時的註冊順序, 之後的動態掛載接在尾端。")]
	public IList<ITool> All {get;set;} = [];

	[Doc("名稱→工具的索引；構造時一次建好, 動態掛載後由 Find 重建。鍵比較用 Ordinal, 與 Find 語義一致。")]
	readonly Dictionary<str, ITool> ByName = new(StringComparer.Ordinal);

	[Doc($$"""
	用給定的工具集合建立註冊表。
	#Prm[{{nameof(Tools)}}][工具集合；不得有兩個同名工具。]
	#Throw[{{nameof(ArgumentException)}}][存在同名工具時拋出，訊息帶重複的名字。]
	""")]
	public partial SvcToolRegistry(IEnumerable<ITool> Tools);

	[Doc("按名查找；找不到回 null。名字比較區分大小寫。清單比索引長時先重建索引(動態掛載過)。")]
	public partial ITool? Find(str Name);

	[Doc("把 All 重新灌進索引; 重名保留先掛者。")]
	private partial void Resync();
}
