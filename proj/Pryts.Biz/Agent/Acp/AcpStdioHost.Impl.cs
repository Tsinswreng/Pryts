namespace Pryts.Biz.Agent.Acp;

using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpStdioHost)}} 的實現。")]
public static partial class AcpStdioHost {
	public static partial async Task Run(Stream In, Stream Out, IAgentSvc Svc, ISessionStore Store, CT Ct) {
		// 1: 先把日誌趕到 stderr。這一步必須早於任何可能寫日誌的動作(包括建伺服器),
		//    否則第一條日誌就會跟著協議跑到 stdout 上。
		AppLog.Inst.InnerLogger = new AcpStderrLogger("Pryts.Acp");

		// 2: 建連線並跑到 EOF 或取消; 設定用預設值, 宿主若需要自訂可自行建 AcpServer。
		var Server = new AcpServer(Svc, Store, new AcpServerCfg());
		await Server.Run(In, Out, Ct).ConfigureAwait(false);

		// 3: 收尾時也留一條訊息在 stderr, 方便宿主判斷是正常結束還是被砍。
		AppLog.Info($"{nameof(AcpStdioHost)}: the ACP connection finished.");
	}
}
