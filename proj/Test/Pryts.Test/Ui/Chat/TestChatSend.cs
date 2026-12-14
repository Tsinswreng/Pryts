using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本文件只測「發送與事件套用」；聲明在本檔，實現在 TestChatSend.Impl.cs。
public partial class TestVmChat {
	public partial void RegisterChatSend();

	[Doc("發送後，增量接到助手氣泡、已提交回覆覆蓋碎片、狀態列顯示完成。")]
	public partial Task<nil> Chat_Send_AppendsDeltasIntoAssistantBubble(obj? O);

	[Doc("跟隨與接收端送同一條事件時只套用一次（靠事件 id 去重）。")]
	public partial Task<nil> Chat_Follow_AndSink_DeduplicateSameEvent(obj? O);
}

public partial class TestVmChat {
	[Doc("串流完成的助手訊息要有事件 id、時間與所屬輪次。")]
	public partial Task<nil> Chat_Streaming_SetsAssistantMeta(obj? O);
}
