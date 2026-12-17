namespace Pryts.Server.Headless;

using Tsinswreng.CsCore;

[Doc("""
無界面模式的退出碼。

*為何要明確三個值*: 腳本與 CI 只看得懂退出碼；把「參數錯」與「模型／工具失敗」分開，
呼叫方才分得出是「自己叫錯了」還是「這次執行失敗了」。
""")]
public static class HeadlessExit {
	[Doc("成功：本輪以 end_turn 結束。")]
	public const i32 Ok = 0;

	[Doc("失敗：模型或工具鏈路出錯，或本輪未自然結束。")]
	public const i32 Failure = 1;

	[Doc("參數錯：缺值、未知選項、模式衝突、會話不存在。")]
	public const i32 BadArgs = 2;
}
