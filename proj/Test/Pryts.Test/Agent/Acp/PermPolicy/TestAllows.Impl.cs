namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Pryts.Core.Agent;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpPermPolicy)}} 的實現。")]
public partial class TestAcpPermPolicy {
	public partial void RegisterAllows() {
		this.AddTestCase(nameof(Allows_FullAllowsEverything), Allows_FullAllowsEverything!);
		this.AddTestCase(nameof(Allows_ReadOnlyDeniesWritesAndCommands), Allows_ReadOnlyDeniesWritesAndCommands!);
	}

	public partial Task<obj?> Allows_FullAllowsEverything(obj? O) {
		var T = Assert.IsTrue;
		// 1: 完全權限就是全放行, 不再逐類判斷。
		foreach (var Kind in Enum.GetValues<EAcpToolKind>()) {
			T(
				AcpPermPolicy.Allows(EPermMode.Full, Kind)
				, $"Full must allow {Kind}"
			);
		}
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> Allows_ReadOnlyDeniesWritesAndCommands(obj? O) {
		var T = Assert.IsTrue;
		// 1: 只讀模式放行的是「不寫本機、不起命令」的幾類。
		T(AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Read), "read is allowed");
		T(AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Search), "search is allowed");
		T(AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Think), "think is allowed");
		T(AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Fetch), "fetch is allowed");
		// 2: 其餘一律拒絕; 未知分類(Other)必須 fail closed。
		T(!AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Edit), "edit is denied");
		T(!AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Delete), "delete is denied");
		T(!AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Move), "move is denied");
		T(!AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Execute), "execute is denied");
		T(!AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Other), "an unknown tool kind must be denied");
		return Task.FromResult<obj?>(NIL);
	}
}
