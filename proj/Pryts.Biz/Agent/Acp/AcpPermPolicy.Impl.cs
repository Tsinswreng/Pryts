namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Agent;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpPermPolicy)}} 的實現。")]
public static partial class AcpPermPolicy {
	public static partial bool Allows(EPermMode Mode, EAcpToolKind Kind) {
		// 1: 完全權限: 一切工具都放行, 不再逐項判斷。
		if (Mode == EPermMode.Full) {
			return true;
		}
		// 2: 只讀模式: 只放行不寫本機、不起命令的分類; 未知分類(Other)一律拒絕。
		return Kind switch {
			EAcpToolKind.Read => true,
			EAcpToolKind.Search => true,
			EAcpToolKind.Think => true,
			EAcpToolKind.Fetch => true,
			_ => false,
		};
	}
}
