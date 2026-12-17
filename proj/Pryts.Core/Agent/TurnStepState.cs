namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
一個「步」的循環狀態（審查函-1, 從 {{nameof(SvcAgent.Prompt)}} 的局部變量收攏）。

*爲何收攏成類*: 取消或出錯時的收尾要讀「已公告的 ToolCall 數、已回填的結果下標、
當前累積器」——散在局部變量裏就得一路當參數傳, 拆函數時每個都要複製一份, 漏傳就是洞。
收攏後收尾路徑只拿這一個物件。
""")]
public class TurnStepState {
	[Doc("本步的模型回覆累積器; 串流進行中有效。")]
	public AssistantAcc? Acc {get;set;}

	[Doc("本步要求並已全部公告（寫進日誌）的工具調用。")]
	public IList<ToolCall>? Calls {get;set;}

	[Doc("與 Calls 對位的結果槽; RunTools 保證每個位置最終非 null。")]
	public ToolOut?[]? Outs {get;set;}

	[Doc("與 Calls 對位的「結果已寫進日誌」標記; 收尾補齊時跳過它們。")]
	public bool[]? Done {get;set;}

	[Doc($$"""
	已寫進日誌的 ToolCall 數量。
	取消發生在「寫調用」與「回填結果」之間時, 只能補「已經公告過」的那些結果,
	否則會出現沒有對應調用的孤立 ToolResult。
	""")]
	public i32 Announced {get;set;}

	[Doc("本步使用的模型名; Usage 事件與錯誤回填要用。")]
	public str? Model {get;set;}

	[Doc("重置到「步開始」狀態; 每步循環體開頭呼叫。")]
	public void Reset() {
		Acc = new AssistantAcc();
		Calls = null;
		Outs = null;
		Done = null;
		Announced = 0;
		Model = null;
	}
}
