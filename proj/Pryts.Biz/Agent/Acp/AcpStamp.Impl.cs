namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("{{nameof(AcpStamp)}} 的實現。")]
public static partial class AcpStamp {
	public static partial str? Iso8601(i64 UnixMs) {
		// 1: 0 與負數都代表「本端沒有這個時刻」, 不假裝是 1970 年。
		if (UnixMs <= 0) {
			return null;
		}
		// 2: 固定用 UTC 並採往返格式("O"), 小數位與結尾的 Z 都由格式本身保証。
		var Moment = DateTimeOffset.FromUnixTimeMilliseconds(UnixMs).UtcDateTime;
		return Moment.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
	}
}
