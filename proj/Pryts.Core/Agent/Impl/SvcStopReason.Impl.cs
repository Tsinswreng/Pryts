namespace Pryts.Core.Agent;

// 實現文件：只放 SvcStopReason 各成員的實現，聲明見 SvcStopReason.cs。

public static partial class SvcStopReason {
	// 這四個字串是日誌與 ACP 的對外協議，改字等於改協議，故集中在此。
	public static partial str EndTurn => "end_turn";
	public static partial str Cancelled => "cancelled";
	public static partial str MaxSteps => "max_steps";
	public static partial str Error => "error";

	public static partial str MapFromProvider(str? ProviderReason) {
		// 供應商的停止原因是原樣字串，各家寫法不同；只認得出「自然結束」與「取消」兩類，
		// 其餘(length／content_filter 等)一律視為本步已結束、由循環依「是否還有工具調用」決定續不續步。
		// 這樣即使供應商新增一個沒見過的原因，也不會把整輪誤判成錯誤。
		return ProviderReason switch {
			null => EndTurn,
			"" => EndTurn,
			"cancelled" => Cancelled,
			_ => EndTurn,
		};
	}

	public static partial bool IsKnown(str Reason) {
		return Reason is "end_turn" or "cancelled" or "max_steps" or "error";
	}
}
