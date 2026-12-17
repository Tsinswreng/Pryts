using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 主檔: 被測對象與分片串接。被測的是 ModelCatalog 的多供應商解析(供應商鍵、
// 能力聲明、三級回退、兼容層、模型引用語義)。
public partial class TestModelProviders : Tester{

	public override void Init(){
		RegisterParseProviders();
		RegisterResolve();
		RegisterLegacyCompat();
	}
}
