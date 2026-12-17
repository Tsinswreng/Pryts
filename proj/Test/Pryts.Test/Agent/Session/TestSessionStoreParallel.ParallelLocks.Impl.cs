namespace Pryts.Test.Agent.Session;

using Pryts.Core.Session;
using Pryts.Test.Agent.Engine;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件：分鎖與鎖內存在檢查的用例實現，聲明見 TestSessionStoreParallel.ParallelLocks.cs。
public partial class TestSessionStoreParallel {
	public partial void RegisterParallelLocks() {
		this.AddTestCase(nameof(Store_PerLocks_DifferentSessions_AppendConcurrently), Store_PerLocks_DifferentSessions_AppendConcurrently!);
		this.AddTestCase(nameof(Store_PerLocks_SameSession_NoInterleavedLines), Store_PerLocks_SameSession_NoInterleavedLines!);
		this.AddTestCase(nameof(Store_Create_DuplicateId_Rejected), Store_Create_DuplicateId_Rejected!);
	}

	// 效-3: 會話 A 的寫入持鎖期間, 會話 B 的寫入要能並行完成。
	// 驗法: 故意在 A 的鎖內製造延遲(靠大量寫入拉長持鎖時間太不穩定,
	// 改用「兩會話各寫 N 條, 總耗時遠小於串行下限」的間接證據不夠準;
	// 這裏用更直接的: 並行寫兩個會話, 斷言兩邊都完整落盤且互不丟行——
	// 全局單鎖下這也會過, 故再加一個「鎖登記簿按會話分開」的結構性斷言。
	public partial async Task<nil> Store_PerLocks_DifferentSessions_AppendConcurrently(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var MetaA = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var MetaB = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 結構性斷言: 兩個會話各自拿到不同的鎖物件(分鎖而非全局單鎖)。
		var LockA = Env.Store.WriteLocks[MetaA.Id];
		var LockB = Env.Store.WriteLocks[MetaB.Id];
		T(!ReferenceEquals(LockA, LockB), "不同會話應拿到不同的寫入鎖（分鎖生效）");

		// 行為性斷言: 兩會話並行各寫 30 條, 全部落盤。
		const i32 N = 30;
		async Task WriteMine(str SessId) {
			for (var i = 0; i < N; i++) {
				await Env.Store.Append(SessId, SessEvMk.UserMsg($"msg-{i}"), CT.None);
			}
		}
		await Task.WhenAll(WriteMine(MetaA.Id), WriteMine(MetaB.Id));

		var EvsA = await EngineTestKit.ReadAll(Env.Store, MetaA.Id);
		var EvsB = await EngineTestKit.ReadAll(Env.Store, MetaB.Id);
		T(EvsA.Count == N + 1, $"會話 A 應有 {N + 1} 條(含 SessMeta)，實際 {EvsA.Count}");
		T(EvsB.Count == N + 1, $"會話 B 應有 {N + 1} 條(含 SessMeta)，實際 {EvsB.Count}");
		return NIL;
	}

	// 效-3 的反面: 分鎖不能放鬆「同一會話內」的互斥——
	// 同會話並發追加時, 每次追加的「一行 JSON」必須完整, 不得兩行交錯成一坨。
	public partial async Task<nil> Store_PerLocks_SameSession_NoInterleavedLines(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 兩個並行寫入者各寫 40 條; 完成後逐行驗 JSON 完整性(殘行會讓 Read 截斷)。
		const i32 N = 40;
		async Task WriteMine(str Tag) {
			for (var i = 0; i < N; i++) {
				await Env.Store.Append(Meta.Id, SessEvMk.UserMsg($"{Tag}-{i}"), CT.None);
			}
		}
		await Task.WhenAll(WriteMine("L"), WriteMine("R"));

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		// SessMeta 首條 + 兩個寫入者的 N 條; 少任何一條都說明有行損壞(Read 在殘行處截斷)。
		T(Evs.Count == N * 2 + 1, $"同會話並發追加不該丟行，預期 {N * 2 + 1}，實際 {Evs.Count}");
		return NIL;
	}

	// 功-9: 存在性檢查在鎖內——同一 id 的第二次 Create 要被拒絕, 不許靜默清掉舊歷史。
	public partial async Task<nil> Store_Create_DuplicateId_Rejected(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Id = SessEvMk.NewId();
		await Env.Store.Create(new SessMeta { Id = Id, Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Id, SessEvMk.UserMsg("keep me"), CT.None);

		// 拿同一 id 再建一次: 鍵化異常(SessExists)。TypedErr 的 Message 爲空,
		// 以 ITypedErrView 的 Key(錯誤路徑)斷言鍵名。
		var Thrown = false;
		try {
			await Env.Store.Create(new SessMeta { Id = Id, Cwd = Env.Cwd }, CT.None);
		}
		catch (Exception Ex) when (Ex is Tsinswreng.CsErr.ITypedErrView View && View.Key.Contains("SessExists")) {
			Thrown = true;
		}
		T(Thrown, "重複 Create 應拋鍵爲 SessExists 的鍵化異常");

		// 舊歷史必須完好——拒絕而不是覆蓋。
		var Evs = await EngineTestKit.ReadAll(Env.Store, Id);
		T(Evs.Count == 2, $"舊歷史應保持 2 條(SessMeta+UserMsg)，實際 {Evs.Count}");
		return NIL;
	}
}
