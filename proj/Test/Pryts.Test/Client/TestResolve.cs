using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 本分片: 模型引用的三級解析與窗口回退。
public partial class TestModelProviders{
	public partial void RegisterResolve();
	public partial Task<nil> Resolve_ExplicitSlash_HitsExactProvider(obj? O);
	public partial Task<nil> Resolve_BareId_UniqueHit_Wins(obj? O);
	public partial Task<nil> Resolve_BareId_MultiHit_DefaultProviderWins(obj? O);
	public partial Task<nil> Resolve_ZeroHit_PassthroughOnDefault(obj? O);
	public partial Task<nil> Resolve_ContextWindow_ThreeLevelFallback(obj? O);
}
