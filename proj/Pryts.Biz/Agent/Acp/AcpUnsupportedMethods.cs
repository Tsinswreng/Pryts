namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
一條「本端明確不支援」的方法, 以及對客戶端說明的原因。

*為何要有這張表, 而不是一律回 MethodNotFound*: 協議要求「不支援的介面明確拒絕, 不靜默假裝支援」。
回 -32601 是對的, 但只給一句 method not found 會讓客戶端以為是打錯字;
帶上原因客戶端才好判斷是版本不合還是本端刻意不做。
""")]
public class AcpUnsupportedMethod {
	[Doc("方法名。")]
	public str Method { get; set; } = "";
	[Doc("給客戶端看的原因, 英文一句話。")]
	public str Reason { get; set; } = "";
}

[Doc("""
本端刻意不實作的 ACP 方法清單, 與查表入口。

*範圍*: 客戶端檔案系統、終端、會話模式、會話載入／改標題、計劃與命令。
(`session/delete` 已實作, 不在這張表裡。)
這些不是「還沒做」就是「本端明確不做」: 檔案與終端由 Pryts 自己的工具層直接操作本機,
不經客戶端; 會話模式與逐次審批見 {{nameof(Pryts.Core.Agent.EPermMode)}} 只有兩檔的設計。
""")]
public static partial class AcpUnsupportedMethods {
	[Doc("方法名 → 原因的唯一一份; 第一次查表時才建。")]
	static readonly Lazy<Dictionary<str, str>> Table = new(MkTable);

	[Doc("""
	取全部條目。

	#Rtn[方法名 → 原因; 每次呼叫都回同一份內容, 呼叫方只讀]
	""")]
	public static partial IList<AcpUnsupportedMethod> All();

	[Doc("""
	按方法名查原因。

	#Prm[Method][方法名]
	#Rtn[原因; 不在表裡回 null]
	""")]
	public static partial str? FindReason(str Method);
}
