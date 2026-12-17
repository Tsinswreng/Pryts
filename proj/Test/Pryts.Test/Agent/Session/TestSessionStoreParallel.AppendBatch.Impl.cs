namespace Pryts.Test.Agent.Session;

using Pryts.Core.Session;
using Pryts.Test.Agent.Engine;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件：批量追加用例的實現，聲明見 TestSessionStoreParallel.AppendBatch.cs。
public partial class TestSessionStoreParallel {
	public partial void RegisterAppendBatch() {
		this.AddTestCase(nameof(Store_AppendBatch_WritesAllInOrder), Store_AppendBatch_WritesAllInOrder!);
		this.AddTestCase(nameof(Store_AppendBatch_Empty_NoOp), Store_AppendBatch_Empty_NoOp!);
	}

	// 效-4: AppendBatch 一次開檔寫完整批, 順序與內容嚴格對應。
	public partial async Task<nil> Store_AppendBatch_WritesAllInOrder(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		var Batch = new List<SessEv> {
			SessEvMk.UserMsg("b1"),
			SessEvMk.AssistantMsg("b2", null, "m"),
			SessEvMk.UserMsg("b3"),
		};
		await Env.Store.AppendBatch(Meta.Id, Batch, CT.None);

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		// SessMeta + 3 條批量事件; 順序不變, id 不變(原樣落盤, 不重建)。
		T(Evs.Count == 4, $"批量後應有 4 條，實際 {Evs.Count}");
		T(Evs[1].Id == Batch[0].Id && Evs[2].Id == Batch[1].Id && Evs[3].Id == Batch[2].Id,
			"批量事件的 id 應原樣落盤");
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,UserMsg,AssistantMsg,UserMsg"
			,$"順序應保持，實際 {EngineTestKit.TypeSeq(Evs)}"
		);
		return NIL;
	}

	// 效-4: 空批次是無操作, 不建檔不報錯。
	public partial async Task<nil> Store_AppendBatch_Empty_NoOp(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var Before = await EngineTestKit.ReadAll(Env.Store, Meta.Id);

		await Env.Store.AppendBatch(Meta.Id, [], CT.None);

		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(After.Count == Before.Count, $"空批次不該改變日誌，實際 {After.Count}");
		return NIL;
	}
}
