using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 本分片: --run 入口(退出碼語義、等標題)。
public partial class TestHeadlessRunner{
	public partial void RegisterRun();
	public partial Task<nil> Run_EndTurn_ExitsZero(obj? O);
	public partial Task<nil> Run_NonEndTurn_ExitsOne(obj? O);
	public partial Task<nil> Run_WaitsForTitleWork_BeforeExit(obj? O);
	public partial Task<nil> Run_NoTitleWork_DoesNotBlock(obj? O);
}
