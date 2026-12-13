namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
時間戳的線上格式。

*為何要集中*: ACP 的 `updatedAt` 要求 ISO 8601, 而本端一律用 Unix 毫秒;
兩邊格式不同, 若各處自己拼字串, 時區與小數位就會不一致。
本類只做一件事: 毫秒 → 帶 `Z` 的 UTC 文字。
""")]
public static partial class AcpStamp {
	[Doc("""
	把 Unix 毫秒轉成 ISO 8601 的 UTC 文字。

	*邊界*: 不大於 0 視為「沒有這個時刻」, 回 null, 呼叫方就不寫這個欄位;
	負數是 1970 之前的時刻, 本專案不會用到, 一併當作沒有。

	#Prm[UnixMs][Unix 毫秒]
	#Rtn[例如 `2026-12-13T14:27:00.0000000Z`; 無值時 null]
	""")]
	public static partial str? Iso8601(i64 UnixMs);
}
