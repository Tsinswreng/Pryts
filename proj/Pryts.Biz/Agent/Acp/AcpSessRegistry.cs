namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
本連線上所有 ACP 會話的登記簿。

*為何要一把鎖*: 讀取迴圈、各請求的處理任務、事件回調都會碰同一份表;
框架不保証這些在同一執行緒上。用一把粗粒度鎖換取「不必推理競態」,
這裡的操作都是 O(1) 的字典動作, 不會成為瓶頸。
*為何單輪由這裡管*: 「同一會話同時只跑一輪」是連線層的約束, 放在登記簿上
才不會出現兩個 prompt 同時通過檢查的縫隙。
""")]
public partial class AcpSessRegistry {
	[Doc("會話 id → 會話狀態。")]
	readonly Dictionary<str, AcpSession> _Map = new(StringComparer.Ordinal);

	[Doc("保護 `_Map` 與各會話回合狀態的鎖。")]
	readonly Lock _Lock = new();

	[Doc("""
	登記(或覆蓋)一個會話。

	*何時覆蓋*: `session/resume` 對一個本連線已經持有的會話再呼一次時,
	用持久化的中繼資料刷新本地狀態, 但不動正在跑的輪。

	#Prm[Sess][會話狀態]
	""")]
	public partial void Add(AcpSession Sess);

	[Doc("""
	按 id 取會話。

	#Prm[SessId][會話 id]
	#Rtn[會話; 未曾登記或已關閉時 null]
	""")]
	public partial AcpSession? Find(str SessId);

	[Doc($$"""
	若會話沒有在跑的輪, 移除它並回傳狀態。

	*與 {{nameof(Remove)}} 的差別*: 刪除會話時不能在還有輪在跑的時候把登記簿清掉,
	否則該輪收尾時就沒有記錄可依, 也無法對「正在跑」這件事回一個明確錯誤。
	本方法把「檢查沒有在跑」與「移除」放在同一把鎖裡完成。

	#Prm[SessId][會話 id]
	#Prm[Sess][被移除的會話; 本連線未持有時 null]
	#Prm[Busy][會話仍持有在跑的一輪時為真]
	#Rtn[確實移除了為真]
	""")]
	public partial bool TryRemoveIdle(str SessId, out AcpSession? Sess, out bool Busy);

	[Doc("""
	移除會話並回傳被移除的狀態。

	#Prm[SessId][會話 id]
	#Rtn[被移除的會話; 本來就沒有時 null]
	""")]
	public partial AcpSession? Remove(str SessId);

	[Doc("""
	目前的會話快照; 停機時用來逐一取消在跑的輪。

	#Rtn[會話清單的副本; 呼叫方可以安全遍歷]
	""")]
	public partial IList<AcpSession> Snapshot();

	[Doc("""
	開始一輪: 佔住該會話的單輪名額。

	*為何要與登記簿同一把鎖*: 兩步(檢查有沒有在跑、登記取消源)必須原子完成,
	否則兩個並行的 prompt 會同時看到「沒有在跑」。

	#Prm[SessId][會話 id]
	#Prm[Cts][本輪的取消源]
	#Rtn[佔位成功為真; 會話不存在或已有在跑的輪為假]
	""")]
	public partial bool TryBeginTurn(str SessId, CancellationTokenSource Cts);

	[Doc("""
	結束一輪: 釋放名額。

	*為何要比對 Cts*: 舊的一輪結束時, 新的一輪可能已經開始;
	只清掉「自己那一個」才不會誤殺。

	#Prm[SessId][會話 id]
	#Prm[Cts][本輪自己的取消源]
	""")]
	public partial void EndTurn(str SessId, CancellationTokenSource Cts);
}
