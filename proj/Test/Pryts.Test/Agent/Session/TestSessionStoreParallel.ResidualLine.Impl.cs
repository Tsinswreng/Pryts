namespace Pryts.Test.Agent.Session;

using System.Text;
using Pryts.Core.Session;
using Pryts.Test.Agent.Engine;
using Tsinswreng.CsCore;
using Tsinswreng.CsTreeTest;

// 實現文件：殘行改寫用例的實現，聲明見 TestSessionStoreParallel.ResidualLine.cs。
public partial class TestSessionStoreParallel {
	public partial void RegisterResidualLine() {
		this.AddTestCase(nameof(Store_ResidualLine_RewriteMatchesRead), Store_ResidualLine_RewriteMatchesRead!);
	}

	// 功-6: 崩潰殘行(最後一行 JSON 不完整)不該鎖死改寫——
	// TruncateBefore 的截斷點要與 Read 讀到的內容一致。
	public partial async Task<nil> Store_ResidualLine_RewriteMatchesRead(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var A = SessEvMk.UserMsg("A");
		var B = SessEvMk.UserMsg("B");
		await Env.Store.Append(Meta.Id, A, CT.None);
		await Env.Store.Append(Meta.Id, B, CT.None);

		// 1: 模擬崩潰殘行——直接往日誌尾巴補半行 JSON(不完整)。
		var EvPath = System.IO.Path.Combine(Env.Store.SessionsRoot, Meta.Id, "session.jsonl");
		await System.IO.File.AppendAllTextAsync(EvPath, """{"Id":"01BROKEN","Type":"UserMsg","Text":"resi""", CT.None);

		// 2: Read 在殘行處截斷——只讀得到 SessMeta, A, B 三條。
		var Read = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Read.Count == 3, $"Read 應在殘行處截斷為 3 條，實際 {Read.Count}");

		// 3: 改寫不再被壞行鎖死。截斷到 B 之前: 改寫後應只剩 SessMeta, A,
		//    且殘行一併消失(它在被截斷範圍之後)。
		var Ok = await Env.Store.TruncateBefore(Meta.Id, B.Id, CT.None);
		T(Ok, "帶殘行的日誌應仍能改寫（與 Read 一致的截斷策略）");

		var After = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(After.Count == 2, $"改寫後應剩 2 條(SessMeta, A)，實際 {After.Count}");
		T(After[1].Id == A.Id, "存活的最後一條應是 A");
		return NIL;
	}
}
