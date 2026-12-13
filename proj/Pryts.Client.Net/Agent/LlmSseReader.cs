namespace Pryts.Client.Net.Agent;

using System.Text;
using Tsinswreng.CsCore;

[Doc("""
SSE 事件讀取器。

*為何不按行回給呼叫方*: 協議的單位是「事件」而不是「行」——一個事件的 `data` 可以拆成多行,
呼叫方若自己拼行, 就要在串流循環裡再養一份狀態機。這裡把行摺疊成事件, 上層只看事件。
""")]
internal static partial class LlmSseReader{
	[Doc($$"""
	讀出下一個事件。
	#Prm[{{nameof(Reader)}}][響應體的文字讀取器。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[下一個事件; 串流正常結束且沒有殘留的 `data` 時為 null。]
	""")]
	public static partial Task<LlmSseEv?> ReadAsync(TextReader Reader, CT Ct);

	[Doc("把累積的內容封成事件物件。")]
	private static partial LlmSseEv MkEv(str? EvName, StringBuilder Data);
}
