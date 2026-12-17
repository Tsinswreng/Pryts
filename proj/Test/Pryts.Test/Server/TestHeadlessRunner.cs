using Pryts.Headless;
using Pryts.Test.Agent.Acp.Fakes;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 主檔: 被測對象與分片串接。被測的是 HeadlessRunner 三入口
// (run/list/delete)的退出碼語義與「等標題生成」邏輯, 引擎用假件。
public partial class TestHeadlessRunner : Tester{

	// 測試環境: 臨時會話根＋假引擎。每個用例自己 MkEnv, 不共用狀態。
	internal static RunnerEnv MkEnv(){
		return RunnerEnv.Mk();
	}

	public override void Init(){
		RegisterRun();
		RegisterListDelete();
	}
}
