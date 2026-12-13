namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

public partial class LazyAgentSvc{

	public partial LazyAgentSvc(IServiceProvider Sp){
		this.Sp = Sp;
	}

	public partial Task<SessMeta> CreateSess(str? Cwd, str? Model, CT Ct){
		return Real.CreateSess(Cwd, Model, Ct);
	}

	public partial Task<str> Prompt(PromptReq Req, IAgentEvSink? Sink, CT Ct){
		return Real.Prompt(Req, Sink, Ct);
	}

	public partial void Cancel(str SessId){
		Real.Cancel(SessId);
	}

	public partial IAsyncEnumerable<SessEv> Follow(str SessId, CT Ct){
		return Real.Follow(SessId, Ct);
	}

	public partial Task<SessMeta> Fork(str SessId, str? FromEvId, CT Ct){
		return Real.Fork(SessId, FromEvId, Ct);
	}
}
