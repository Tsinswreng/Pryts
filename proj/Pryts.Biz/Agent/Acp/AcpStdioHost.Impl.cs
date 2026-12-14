namespace Pryts.Biz.Agent.Acp;

using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpStdioHost)}} 的實現。")]
public static partial class AcpStdioHost {
	public static partial Task Run(Stream In, Stream Out, IAgentSvc Svc, ISessionStore Store, CT Ct) {
		// 1: 五參數版本 = 宿主沒顯式傳設定。此時優先用宿主註冊的工廠
		//    (見 AcpServerCfg.DefaultFactory): 它知道配置裡的 Model 與 Models;
		//    沒有工廠才退回空白設定。這修掉了「五參數版本公布空 model 下拉」。
		var Effective = AcpServerCfg.DefaultFactory?.Invoke() ?? new AcpServerCfg();
		return Run(In, Out, Svc, Store, Effective, Ct);
	}

	public static partial async Task Run(
		Stream In, Stream Out, IAgentSvc Svc, ISessionStore Store, AcpServerCfg? Cfg, CT Ct
	) {
		// 1: 先把日誌趕到 stderr。這一步必須早於任何可能寫日誌的動作(包括建伺服器),
		//    否則第一條日誌就會跟著協議跑到 stdout 上。
		AppLog.Inst.InnerLogger = new AcpStderrLogger("Pryts.Acp");

		// 2: 建連線並跑到 EOF 或取消; 沒給設定時用預設值。
		var Server = new AcpServer(Svc, Store, Cfg ?? new AcpServerCfg());
		await Server.Run(In, Out, Ct).ConfigureAwait(false);

		// 3: 收尾時也留一條訊息在 stderr, 方便宿主判斷是正常結束還是被砍。
		AppLog.Info($"{nameof(AcpStdioHost)}: the ACP connection finished.");
	}
}
