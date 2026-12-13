namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Agent;
using Tsinswreng.CsCore;

[Doc("""
工具放行策略: 由權限模式直接決定, 全程不逐次詢問。

*為何是純函數*: 本端只有兩檔權限({nameof(EPermMode)}), 不存在「問一下用戶」這條路徑。
把判定寫成純函數, 引擎在放行工具前就能直接查, 不必先問 ACP 客戶端,
也就不會出現「協議要求逐次審批」的假象。
*協議關係*: ACP 的 `session/request_permission` 是 agent 向 client 發的請求;
本端從不發它——判定結果完全由本函數給出, 客戶端也就永遠不會被彈窗打斷。
""")]
public static partial class AcpPermPolicy {
	[Doc("""
	判斷某個工具分類在此權限模式下是否放行。

	*只讀模式放行什麼*: 讀取、搜尋、推理、取得外部資料——這幾類不寫本機、不起命令。
	*未知分類一律拒絕*: `Other` 代表本端不認識這個工具, 只讀模式下不能假定它安全;
	完全權限模式則全放行。

	#Prm[Mode][當前權限模式]
	#Prm[Kind][工具分類]
	#Rtn[放行為真]
	#Eg[
		```cs
		AcpPermPolicy.Allows(EPermMode.ReadOnly, EAcpToolKind.Execute); // false
		AcpPermPolicy.Allows(EPermMode.Full, EAcpToolKind.Execute);     // true
		```
	]
	""")]
	public static partial bool Allows(EPermMode Mode, EAcpToolKind Kind);
}
