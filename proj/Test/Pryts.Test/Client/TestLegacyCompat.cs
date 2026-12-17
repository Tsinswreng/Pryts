using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 本分片: 舊鍵兼容層(Providers 爲空時合成 default 供應商)。
public partial class TestModelProviders{
	public partial void RegisterLegacyCompat();
	public partial Task<nil> Compat_EmptyProviders_SynthesizesDefault(obj? O);
	public partial Task<nil> Compat_NoBaseUrlAtAll_ReturnsNothing(obj? O);
	public partial Task<nil> Compat_OldModelsKey_StillParses(obj? O);
	public partial Task<nil> Compat_ThinkingDefaultsTrue_LegacyBehaviorKept(obj? O);
}
