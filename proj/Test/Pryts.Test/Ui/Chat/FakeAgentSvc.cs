namespace Pryts.Test.Ui.Chat;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Pryts.Core.Llm;
using Tsinswreng.CsCore;

[Doc("""
假的會話服務：讓用例自己決定一輪之內吐哪些事件與增量。

*為何自己實現接口而不是用 mock 庫*: 用例要看的是「事件到達順序」與「Prompt 收到什麼」，
    一個十幾行的類別就夠，還能把腳本寫在同一處。
""")]
public class FakeAgentSvc : IAgentSvc {
	[Doc("每次 Prompt 的實作；用例在其中透過 sink 吐事件與增量。")]
	public Func<PromptReq, IAgentEvSink?, CT, Task<str>> PromptImpl { get; set; } =
		(_, _, _) => Task.FromResult(SvcStopReason.EndTurn);

	[Doc("收到的提示請求；用來斷言 SessionId、文字與圖片。")]
	public List<PromptReq> Reqs { get; } = [];

	[Doc("收到的接收端；少數用例要直接操作它。")]
	public List<IAgentEvSink?> Sinks { get; } = [];

	[Doc("被取消過的會話 id；停止用例據此確認真的通知了服務。")]
	public List<str> Cancelled { get; } = [];

	[Doc("Follow 要吐的事件腳本；沒設定時是空串流。")]
	public IList<SessEv> FollowScript { get; set; } = [];

	[Doc("按會話分開的 Follow 腳本；重新生成會切到新會話，故需要分別回放。")]
	public Dictionary<str, IList<SessEv>> FollowBySess { get; } = [];

	[Doc("Fork 的實作；默認造一個 id 為 fork-N、ParentId 指向來源的空會話。")]
	public Func<str, str?, CT, Task<SessMeta>> ForkImpl { get; set; } = (SessId, _, _) =>
		Task.FromResult(new SessMeta { Id = "fork-1", ParentId = SessId, Cwd = "" });

	[Doc("Fork 被呼叫的記錄：(來源會話, 截止事件 id)。")]
	public List<(str SessId, str? FromEvId)> Forks { get; } = [];

	public Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct) {
		return Task.FromResult(new SessMeta {
			Id = "fake-sess",
			Cwd = Cwd ?? "",
			Model = Model,
		});
	}

	public Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct) {
		Reqs.Add(Req);
		Sinks.Add(Sink);
		return PromptImpl(Req, Sink, Ct);
	}

	public Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct) {
		Forks.Add((SessId, FromEvId));
		return ForkImpl(SessId, FromEvId, Ct);
	}

	public void Cancel(str SessId) {
		Cancelled.Add(SessId);
	}

	public async IAsyncEnumerable<SessEv> Follow(
		str SessId,
		[System.Runtime.CompilerServices.EnumeratorCancellation] CT Ct
	) {
		var Script = FollowBySess.TryGetValue(SessId, out var Scripted) ? Scripted : FollowScript;
		foreach (var Ev in Script) {
			Ct.ThrowIfCancellationRequested();
			yield return Ev;
			await Task.Yield();
		}
	}
}
