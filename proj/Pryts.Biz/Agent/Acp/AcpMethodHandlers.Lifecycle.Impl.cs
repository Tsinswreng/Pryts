namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Infra.Version;
using Tsinswreng.CsCore;

[Doc("""
握手階段的方法: `initialize` 與 `authenticate`。

*為何獨立一個檔*: 這兩個方法不碰會話, 只描述「本端是什麼、能做什麼」;
與 `session/*` 那組混在一起會讓能力宣告淹沒在業務流程裡。
""")]
public partial class AcpMethodHandlers {
	private partial Task<AcpMethodRtn> HandleInitialize(AcpCall Call, CT Ct) {
		// 1: 客戶端的 protocolVersion 與 clientCapabilities 都不影響本端:
		//    本端不經客戶端讀檔、不開終端, 故不需要按客戶端能力降級。
		var Result = AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteNumber(AcpWire.ProtocolVersion, AcpMethods.ProtocolVersion);

			// 2: 能力宣告即真實邊界: 收圖片, 不收音訊與內嵌上下文; 沒有 MCP、沒有 loadSession。
			W.WriteStartObject(AcpWire.AgentCapabilities);
			W.WriteBoolean("loadSession", false);
			W.WriteStartObject("promptCapabilities");
			W.WriteBoolean("image", true);
			W.WriteBoolean("audio", false);
			W.WriteBoolean("embeddedContext", false);
			W.WriteEndObject();
			W.WriteStartObject("mcpCapabilities");
			W.WriteBoolean("http", false);
			W.WriteBoolean("sse", false);
			W.WriteEndObject();
			W.WriteStartObject("sessionCapabilities");
			// 空物件即「支援」: list、resume、close、delete 四個生命週期方法。
			W.WriteStartObject("list");
			W.WriteEndObject();
			W.WriteStartObject("resume");
			W.WriteEndObject();
			W.WriteStartObject("close");
			W.WriteEndObject();
			W.WriteStartObject("delete");
			W.WriteEndObject();
			W.WriteEndObject();
			W.WriteEndObject();

			// 3: 不提供任何登入方式: 本端不需要身分驗證。
			W.WriteStartArray(AcpWire.AuthMethods);
			W.WriteEndArray();

			// 4: 身分資訊; 版本取建置時嵌進程式的清單, 讀不到就給 0.0.0 而不是空白。
			W.WriteStartObject(AcpWire.AgentInfo);
			W.WriteString(AcpWire.Name, Cfg.AgentName);
			W.WriteString(AcpWire.Version, MkVersion());
			W.WriteEndObject();

			W.WriteEndObject();
		});
		return Task.FromResult(AcpMethodRtn.Ok(Result));
	}

	private partial Task<AcpMethodRtn> HandleAuthenticate(AcpCall Call, CT Ct) {
		// 1: 無論客戶端傳什麼方法 id, 都當成「不需要登入」直接成功;
		//    回錯誤會讓客戶端卡在登入步驟, 而本端根本沒有需要授權的東西。
		return Task.FromResult(AcpMethodRtn.Ok());
	}

	[Doc("""
	取本端版本字串。

	#Rtn[形如 `0.1.0`; 清單缺失時 `0.0.0`]
	""")]
	private static partial str MkVersion() {
		// 1: 版本清單由建置時嵌入; 沒有嵌入時 GetProduct 回空殼, 這裡補一個合法版本號。
		var SemVer = ToolBuildInfo.GetProduct().SemVer;
		return string.IsNullOrWhiteSpace(SemVer) ? "0.0.0" : SemVer;
	}
}
