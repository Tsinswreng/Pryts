namespace Pryts.Client.Net.Agent;

using System.Text;
using Tsinswreng.CsCore;

[Doc("""
SSE 事件讀取器。

*為何不按行回給呼叫方*: 協議的單位是「事件」而不是「行」——一個事件的 `data` 可以拆成多行,
呼叫方若自己拼行, 就要在串流循環裡再養一份狀態機。這裡把行摺疊成事件, 上層只看事件。

*為何不用現成庫(如 System.Net.ServerSentEvents)*:
1. 這個 Reader 消費的是「已經過 HttpClient 拿到的響應流」, 不是 HttpRequestMessage——
   現成庫的入口綁在它自己的請求管線上, 硬接就得改動逾時與重試的實現位置;
2. 事件摺疊的規則總共十來行(空行分界、冒號註釋、`data:` 多行拼接), 驗證成本
   低於引入一個帶自己版本週期的依賴;
3. 這條路徑是 NativeAOT 裁剪敏感區, 少一個依賴就少一分裁剪意外。
若日後要支援 `Last-Event-ID` 重續或自訂重連策略, 再評估換庫。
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
