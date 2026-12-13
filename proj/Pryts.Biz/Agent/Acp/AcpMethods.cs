namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
ACP agent 端的方法名。

*只放本端真正會處理或會主動發出的方法*: 不在這裡的名字一律由路由回 -32601;
已知但刻意不支援的方法另見 {{nameof(AcpUnsupportedMethods)}}, 那裡的回覆會帶上原因。
""")]
public static class AcpMethods {
	[Doc("""
	本端支援的 ACP 協議版本。

	*為何固定 1*: 本端實作的是穩定 v1 的方法面; 客戶端要求更高版本時,
	按協議回本端支援的版本讓客戶端自己決定是否繼續, 而不是假裝支援。
	""")]
	public const i32 ProtocolVersion = 1;

	[Doc("協商協議版本與能力; 每個連線的第一個請求。")]
	public const str Initialize = "initialize";
	[Doc("登入。本端不需要登入, 一律立即成功。")]
	public const str Authenticate = "authenticate";

	[Doc("建立會話。")]
	public const str SessionNew = "session/new";
	[Doc("發一輪提示; 直到本輪結束才回應。")]
	public const str SessionPrompt = "session/prompt";
	[Doc("取消會話正在進行的一輪; 這是通知, 不回回應。")]
	public const str SessionCancel = "session/cancel";
	[Doc("列出已持久化的會話。")]
	public const str SessionList = "session/list";
	[Doc("恢復一個已持久化但當前未活躍的會話; 不回放舊更新。")]
	public const str SessionResume = "session/resume";
	[Doc("關閉會話, 釋放本連線對它的所有權。")]
	public const str SessionClose = "session/close";
	[Doc("刪除一個已持久化的會話; 不可逆, 日誌與附件一併移除。")]
	public const str SessionDelete = "session/delete";
	[Doc("切換會話的配置選項; 本端只提供 model。")]
	public const str SessionSetConfigOption = "session/set_config_option";

	[Doc("會話更新通知; 由本端主動發給客戶端。")]
	public const str SessionUpdateNotification = AcpWire.SessionUpdate;
}
