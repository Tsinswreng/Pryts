namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
延遲解析的 {{nameof(IAgentSvc)}} 代理。

*為何需要它*: 工具註冊表在建構時會把每個工具都建起來, 而 `subagent`／`interrupt_agent`
需要 {{nameof(IAgentSvc)}}; 但 {{nameof(IAgentSvc)}} 自己的建構子又需要工具註冊表,
直接注入就成了循環依賴。用代理把「解析引擎」延到工具真正執行的那一刻,
那時容器早已建好, 不會再撞循環。

*為何不是 `Func<IAgentSvc?>`*: 代理不改工具的建構子簽名, 既有的工具與測試都不必動。
""")]
public partial class LazyAgentSvc : IAgentSvc{
	[Doc("容器; 只在真正呼叫時才被解析。")]
	public IServiceProvider Sp {get;set;}

	[Doc("真正的引擎; 每次取用都向容器要, 保證拿到的是同一個單例。")]
	IAgentSvc Real{
		get{
			return (IAgentSvc)Sp.GetService(typeof(IAgentSvc))!;
		}
	}

	[Doc("容器裡可能沒有引擎(測試或精簡裝配), 故對外提供可空判斷。")]
	public IAgentSvc? TryReal{
		get{
			return Sp.GetService(typeof(IAgentSvc)) as IAgentSvc;
		}
	}

	[Doc($$"""
	建立代理。
	#Prm[{{nameof(Sp)}}][裝配容器。]
	""")]
	public partial LazyAgentSvc(IServiceProvider Sp);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial void Cancel(str SessId);

	[Doc("轉呼叫真正的引擎。")]
	public partial IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct);

	[Doc("轉呼叫真正的引擎。")]
	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct);
}
