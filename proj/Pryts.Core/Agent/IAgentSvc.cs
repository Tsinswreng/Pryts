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

[Doc("""
運行過程中事件的接收端。

*為何用回調而不是 IAsyncEnumerable*: 一輪之內既有持久事件也有瞬時增量,
接收端(界面／ACP)需要按發生順序即時收到, 回調最直接。
回調必須盡快返回, 不得在裡面阻塞等模型。
""")]
public interface IAgentEvSink{
	[Doc("收到一條事件。增量事件不進日誌, 但照樣從這裡過。")]
	Task OnEv(SessEv Ev, CT Ct);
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

	[Doc("中止該會話正在進行的一輪。沒有進行中的輪時為空操作。")]
	void Cancel(str SessId);

	[Doc("跟隨會話事件; 用於界面訂閱已有會話。")]
	IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct);
}
