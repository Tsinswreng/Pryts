namespace Pryts.Core.Agent;

using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
會話日誌的改寫器（審查三性-1, 從 {{nameof(SvcAgent)}} 拆出）。

*職責邊界*: 只做「找到邊界並叫存儲層改寫」——掃描邊界、下達截斷／刪除。
重入控制（先取消並等在跑的輪收尾）留在引擎, 因爲「誰在跑」只有引擎知道。
*錯誤*: 邊界找不到、目標不是 TurnStart 都是呼叫方用錯, 拋 {{nameof(AgentArgErr)}}
（鍵見 {{nameof(KeysErr)}}.Agent）。
""")]
public partial class SessRewriter {
	[Doc("會話事件來源; 掃描與改寫都經它。")]
	public ISessionStore Store { get; set; } = null!;

	[Doc("以存儲建構。")]
	public partial SessRewriter(ISessionStore Store);

	[Doc($$"""
	把日誌截斷到指定事件之前。
	#Rtn[確實截斷爲真; 找不到該事件爲假（日誌不變）。]
	#Throw[AgentArgErr][事件 id 找不到時不拗返回值直接拗例外——與引擎其餘入口的錯誤語義一致。]
	""")]
	public partial Task TruncateBefore(str SessId, str BeforeEvId, CT Ct);

	[Doc($$"""
	刪掉一整輪: 從指定 TurnStart 到第一個 TurnEnd 或下一個 TurnStart（先到者）。

	*爲何不是「刪到日誌結尾」*: 這一輪可能沒有 TurnEnd（崩潰或工具卡住）,
	直接刪到結尾會把後面正常的輪一起吃掉, 故以「下一個 TurnStart 之前」爲硬邊界。
	#Throw[AgentArgErr][事件找不到, 或不是 TurnStart 時。]
	""")]
	public partial Task RemoveTurn(str SessId, str TurnStartEvId, CT Ct);

	[Doc($$"""
	掃描一輪的刪除邊界。
	#Rtn[要刪到的最後一條事件 id（含）; 一定非 null——最起碼是 TurnStart 本身,
	故存儲層不需要「刪到結尾」的特殊語義。]
	#Throw[AgentArgErr][TurnStartEvId 找不到, 或找到但不是 TurnStart 時。]
	""")]
	private partial Task<str> FindTurnEnd(str SessId, str TurnStartEvId, CT Ct);
}
