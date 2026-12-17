namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
按工具集版本快取的工具聲明清單（審查效-12）。

*爲何快取*: 每步組請求都要給出 {{nameof(ToolDef)}} 清單; 之後接入層把它序列化進 wire。
工具集合不變時每步重建清單、重新做能力過濾是純浪費——長會話裏一步一次, 積少成多。
*版本鍵*: 快取鍵是 {{nameof(IToolRegistry.Version)}}; 註冊表版本變了（增刪或聲明變更）
自然取新值, 不需要主動失效。能力過濾結果（{{nameof(ModelCap)}}.SupportsTools）一併入鍵。
*不可變清單*: 快取對外給同一份參照, 呼叫端不得改它（引擎只讀地放進請求）。
""")]
public partial class ToolDeclCache {
	[Doc("工具註冊表; 版本與聲明都從它取。")]
	public IToolRegistry Tools { get; set; } = null!;

	[Doc("快取鍵（註冊表版本＋能力過濾鍵）→ 快取值。")]
	readonly System.Collections.Concurrent.ConcurrentDictionary<str, IList<ToolDef>> Cache = new(StringComparer.Ordinal);

	[Doc("建構; 註冊表由容器注入。")]
	public partial ToolDeclCache(IToolRegistry Tools);

	[Doc($$"""
	取本步要附給模型的工具聲明。
	#Prm[{{nameof(Cap)}}][本步模型的能力; null 表示能力未知（不過濾）。]
	#Rtn[聲明清單; 模型不支援工具時爲空清單。]
	""")]
	public partial IList<ToolDef> GetDecls(ModelCap? Cap);

	[Doc("清空快取; 測試或強制刷新用。")]
	public partial void Clear();
}
