namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測請求組裝: `LlmMsg` 到 OpenAI 兼容 `messages` 的投影, 以及工具、圖片與採樣參數。

*為何要單獨測*: 這一段錯了, 模型會「看不見剛發生的事」或「拿不到工具」,
症狀是答非所問而不是報錯, 比串流錯誤更難從日誌看出來。
""")]
public partial class TestLlmOpenAi{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterReqBody();

	[Doc("四種角色的消息都要按協議的形狀寫出, 助手消息帶 tool_calls, 工具消息帶 tool_call_id。")]
	public partial Task<nil> ReqBody_Messages(obj? O);

	[Doc("圖片要走 content 陣列的 image_url data URL, 與文字同屬一條消息。")]
	public partial Task<nil> ReqBody_Images_DataUrl(obj? O);

	[Doc("工具清單要把 ParamsSchemaJson 解析成 parameters 物件, 而不是字串。")]
	public partial Task<nil> ReqBody_Tools_ParamsSchema(obj? O);

	[Doc("採樣參數有值才寫; 空工具清單整段省掉; 模型名留空時回配置的預設值。")]
	public partial Task<nil> ReqBody_OptionalParams(obj? O);
}
