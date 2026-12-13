namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片測 `{{nameof(AcpServer.Run)}}` 的整條連線。")]
public partial class TestAcpServer {
	[Doc("掛上用例。")]
	public partial void RegisterRun();

	[Doc("initialize → session/new → session/prompt → 收到更新 → list → set_config_option → close。")]
	public partial Task<obj?> Run_HandshakePromptAndLifecycle(obj? O);

	[Doc("session/cancel 讓進行中的一輪以 cancelled 結束, 且同會話的第二個 prompt 被拒。")]
	public partial Task<obj?> Run_CancelEndsTurn(obj? O);

	[Doc("不支援的方法、壞 JSON、非空 mcpServers 都回標準錯誤。")]
	public partial Task<obj?> Run_UnsupportedAndBadInput(obj? O);

	[Doc("session/resume 依持久化層恢復, cwd 不合或不存在都明確拒絕。")]
	public partial Task<obj?> Run_ResumeFromStore(obj? O);

	[Doc("EOF 即收尾: 取消在跑的輪並讓 Run 返回。")]
	public partial Task<obj?> Run_EofStopsLoop(obj? O);

	[Doc("session/delete 移除持久化會話: 之後 list 看不到, 再刪一次回 -32002。")]
	public partial Task<obj?> Run_DeleteRemovesSession(obj? O);

	[Doc("刪除本連線正在跑的會話: 先取消該輪並釋放所有權, 再刪檔。")]
	public partial Task<obj?> Run_DeleteRunningSession(obj? O);
}
