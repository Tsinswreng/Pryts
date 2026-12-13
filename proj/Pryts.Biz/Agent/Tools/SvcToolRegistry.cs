namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(IToolRegistry)}} 的默認實現。

*工具由容器注入*：構造子收 {{nameof(IEnumerable<ITool>)}}，不在這裡 new 任何工具。
工具的清單屬於裝配階段（{{nameof(DiTools)}}），註冊表只負責查找，
兩件事分開之後，要換工具集合或加宿主自訂工具都不必改本類。

*為何不用 Dictionary*：工具只有個位數，線性查找比維護一份索引更不容易出錯；
且保留 {{nameof(All)}} 的原始順序，提示詞裡列工具時順序穩定。

*重名*：構造時就檢查並拋錯。重名在執行期只會表現為「模型調用的工具悄悄換了一個」，
那比啟動失敗更難查。
""")]
public partial class SvcToolRegistry : IToolRegistry {
	[Doc("全部已註冊的工具；順序即裝配時的註冊順序。")]
	public IList<ITool> All {get;set;} = [];

	[Doc($$"""
	用給定的工具集合建立註冊表。
	#Prm[{{nameof(Tools)}}][工具集合；不得有兩個同名工具。]
	#Throw[{{nameof(ArgumentException)}}][存在同名工具時拋出，訊息帶重複的名字。]
	""")]
	public partial SvcToolRegistry(IEnumerable<ITool> Tools);

	[Doc("按名查找；找不到回 null。名字比較區分大小寫。")]
	public partial ITool? Find(str Name);
}
