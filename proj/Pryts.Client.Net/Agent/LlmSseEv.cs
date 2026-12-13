namespace Pryts.Client.Net.Agent;

using Tsinswreng.CsCore;

[Doc("""
SSE 的一個事件。

*為何只留兩個欄位*: 本協議只用到 `data` 與 `event`; `id` 與 `retry` 對模型串流沒有意義,
解析時直接丟掉, 免得呼叫方誤以為它們有語義。
""")]
internal sealed class LlmSseEv{
	[Doc("事件名; 多數供應商不送, 此時為 null。")]
	public str? Event {get;set;}

	[Doc("`data` 欄位的內容; 同一個事件有多行 `data` 時以換行相連。")]
	public str Data {get;set;} = "";
}
