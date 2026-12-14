namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
一個 ACP 會話在本連線內的狀態。

*它與 {{nameof(Pryts.Core.Session.SessMeta)}} 的差別*: SessMeta 是持久化的事實(工作目錄、標題),
本類是「這個連線對該會話的所有權」——當前有沒有在跑的一輪、本連線是否已關閉它。
*為何要記 {{nameof(Model)}}*: ACP 的 model 配置選項是連線期狀態;
引擎的 {{nameof(Pryts.Core.Agent.IAgentSvc)}} 沒有「改會話模型」的方法,
故本端把它記在這裡, 每一輪提示帶進 {{nameof(Pryts.Core.Agent.PromptReq.Model)}}。
""")]
public class AcpSession {
	[Doc("會話 id; 與 Pryts 的會話 id 是同一個。")]
	public str SessId { get; set; } = "";
	[Doc("工作目錄絕對路徑。")]
	public str Cwd { get; set; } = "";
	[Doc("會話標題; 空字串表示還沒有。")]
	public str Title { get; set; } = "";
	[Doc("會話級選定的模型; null 表示用引擎的預設。")]
	public str? Model { get; set; }

	[Doc("當前這一輪的取消源; null 表示沒有在跑的輪。")]
	public CancellationTokenSource? TurnCts { get; set; }

	[Doc($$"""
	當前這一輪的完成信號; null 表示沒有在跑的輪。

	*為何要有它*: 刪除會話前必須確認引擎真的收完尾(補寫完 {{nameof(Pryts.Core.Session.ESessEvType.TurnEnd)}}),
	否則刪檔之後收尾還在寫, 會把剛刪掉的目錄重建。
	取消只是「請求停止」, 完成信號才是「已經停止」。
	""")]
	public TaskCompletionSource? TurnDone { get; set; }

	[Doc("是否已有在跑的一輪; ACP 規定一個會話同時只能有一輪。")]
	public bool HasActiveTurn => TurnCts is not null;
}
