using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 本分片: Providers JSON 的解析(形狀、能力聲明、容錯)。
public partial class TestModelProviders{
	public partial void RegisterParseProviders();
	public partial Task<nil> Providers_Parse_TwoProviders_ModelsAttached(obj? O);
	public partial Task<nil> Providers_Capability_Defaults_ToolsTrueOthersFalse(obj? O);
	public partial Task<nil> Providers_BadShape_WarnsAndFallsBack(obj? O);
}
