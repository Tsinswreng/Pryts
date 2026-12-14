namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("一次提示請求。")]
public class PromptReq{
	[Doc("目標會話 id。")]
	public str SessId {get;set;} = "";
	[Doc("用戶文字。可為空, 但與 Images 至少要有一個。")]
	public str? Text {get;set;}
	[Doc("隨文字一起送的圖片。")]
	public IList<ImgIn>? Images {get;set;}
	[Doc("本輪覆蓋的模型; null 表示用會話或全域設定。")]
	public str? Model {get;set;}
}


[Doc("瞬時增量的種類。增量不進日誌, 只走接收端。")]
public enum EAgentDeltaKind{
	[Doc("一次助手回覆開始。")]
	AssistantStart,
	[Doc("正文增量。")]
	Text,
	[Doc("思考增量。")]
	Thinking,
	[Doc("一次助手回覆結束; 之後會有一條完整的 AssistantMsg 持久事件。")]
	AssistantEnd,
}

[Doc("""
一次瞬時增量。

*與 SessEv 分開的理由*: 日誌只放已提交的事實, 增量每秒幾十次, 落盤既無用又傷性能。
最終內容由 AssistantMsg 完整提交, 故事件日誌仍是狀態的唯一來源。
""")]
public class AgentDelta{
	[Doc("所屬會話 id。")]
	public str SessId {get;set;} = "";
	[Doc("增量種類。")]
	public EAgentDeltaKind Kind {get;set;}
	[Doc("增量文字。Text／Thinking 用。")]
	public str? Text {get;set;}
	[Doc("相關的工具調用標識, 有則帶。")]
	public str? ToolCallId {get;set;}
	[Doc("相關的工具名, 有則帶。")]
	public str? ToolName {get;set;}
}

[Doc("""
運行過程中事件的接收端。

*為何用回調而不是 IAsyncEnumerable*: 一輪之內既有持久事件也有瞬時增量,
接收端(界面／ACP)需要按發生順序即時收到, 回調最直接。
回調必須盡快返回, 不得在裡面阻塞等模型。
""")]
public interface IAgentEvSink{
	[Doc("收到一條持久事件。")]
	Task OnEv(SessEv Ev, CT Ct);

	[Doc("""
	收到一條瞬時增量。
	*默認空實現*: 只關心已提交事件的接收端(例如測試與記錄器)不必實現它;
	界面與 ACP 這類要串流顯示的接收端才覆寫。
	""")]
	Task OnDelta(AgentDelta Delta, CT Ct) {
		return Task.CompletedTask;
	}
}

[Doc("""
轡對外的會話服務: 建會話、發提示、取消、跟隨。

*一個會話同時只跑一輪*: 重入由實現拒絕, 呼叫方不必自己加鎖。
""")]
public interface IAgentSvc{
	[Doc("建立會話。Cwd 給 null 時用實現的預設工作目錄。")]
	Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct);

	[Doc($$"""
	發一輪提示並在輪結束後返回。
	#Prm[{{nameof(Req)}}][提示內容。]
	#Prm[{{nameof(Sink)}}][事件接收端, 可為 null。]
	#Rtn[本輪的停止原因, 例如 end_turn、cancelled、max_steps、error。]
	""")]
	Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct);

	[Doc($$"""
	從既有會話的某個事件點複製出新會話。
	*用途*: 重新生成、分支嘗試、子智能體帶上下文。
	#Prm[{{nameof(SessId)}}][來源會話。]
	#Prm[{{nameof(FromEvId)}}][截止事件 id(含); 給 null 表示複製全部。]
	#Rtn[新會話的中繼資料; 其 {{nameof(SessMeta.ParentId)}} 指向來源會話。]
	""")]
	Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct);

	[Doc("中止該會話正在進行的一輪。沒有進行中的輪時為空操作。")]
	void Cancel(str SessId);

	[Doc($$"""
	把會話截斷到指定事件之前(該事件與之後全部移除), 用於「編輯重發」。

	*語義*: 截斷後再讀, 只剩分界事件之前的內容; 分界事件本身也會消失。
	*正在跑時*: 先取消並等這一輪真正收尾, 再改寫日誌; 否則收尾補寫的 TurnEnd 會落在截斷之後。
	*原子性*: 由存儲層在同一個寫鎖內完成(暫存檔加換名), 不會出現半份日誌。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(BeforeEvId)}}][分界事件 id。]
	#Throw[{{nameof(ArgumentException)}}][會話不存在, 或分界事件不屬於本會話時。]
	""")]
	Task Rewind(str SessId, str BeforeEvId, CT Ct) {
		throw new NotSupportedException("This agent service does not support rewinding sessions.");
	}

	[Doc($$"""
	刪掉指定的一整輪, 供「編輯後重送」使用。

	*與 {{nameof(Rewind)}} 的差別*: `Rewind` 以任意事件為分界(截到它之前);
	本方法以「輪」為單位, 會把該輪的
	{{nameof(Pryts.Core.Session.ESessEvType.TurnStart)}}、其中的
	{{nameof(Pryts.Core.Session.ESessEvType.SystemPrompt)}}、用戶訊息、助手回覆、
	工具事件與 {{nameof(Pryts.Core.Session.ESessEvType.TurnEnd)}} 一次移除,
	不會留下孤兒 `TurnStart`。

	*邊界*: 與 {{nameof(DeleteTurn)}} 相同——第一個 `TurnEnd` 或下一個 `TurnStart`(先到者);
	兩者都沒有時刪到日誌結尾。
	*正在跑時*: 先取消並等它收尾; 等不到則回明確錯誤。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(TurnStartId)}}][該輪 TurnStart 的 id。]
	#Throw[{{nameof(ArgumentException)}}][會話不存在、事件找不到, 或不是 TurnStart 時。]
	#Throw[{{nameof(InvalidOperationException)}}][這一輪在時限內沒有收尾時。]
	""")]
	Task RewindTurn(str SessId, str TurnStartId, CT Ct) {
		throw new NotSupportedException("This agent service does not support rewinding turns.");
	}

	[Doc($$"""
	刪掉一整輪: 從指定的 {{nameof(Pryts.Core.Session.ESessEvType.TurnStart)}} 到對應的
	{{nameof(Pryts.Core.Session.ESessEvType.TurnEnd)}}, 含其中的工具事件。

	*沒有 TurnEnd 時*: 刪到下一個 `TurnStart` 之前(先到者為準), 而不是刪到日誌結尾,
	故不會把後面那一輪一起吃掉。
	*正在跑時*: 先取消並等它收尾, 再改寫。
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(TurnStartEvId)}}][該輪 TurnStart 事件的 id。]
	#Throw[{{nameof(ArgumentException)}}][會話不存在、事件不存在, 或給的不是 TurnStart 時。]
	""")]
	Task DeleteTurn(str SessId, str TurnStartEvId, CT Ct) {
		throw new NotSupportedException("This agent service does not support deleting turns.");
	}

	[Doc("跟隨會話事件; 用於界面訂閱已有會話。")]
	IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct);
}
