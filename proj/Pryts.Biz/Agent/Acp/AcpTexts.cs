namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
本端自己產生的、會出現在協議上的固定字串。

*為何集中*: 這些字串雖然不是 i18n 資源(ACP 的線上文字不該被翻譯),
但一個字母寫錯就會與客戶端的期望對不上, 或讓兩處說法不一致。
""")]
public static class AcpTexts {
	[Doc("工具沒有名字時的標題; 協議要求 title 必須是能站得住的人話。")]
	public const str UnnamedTool = "tool";

	[Doc("未知方法且不在「明確不支援」清單時給的原因。")]
	public const str UnknownMethod = "This method is not part of the Pryts ACP agent surface.";

	[Doc("同一會話已有在跑的一輪時給的原因。")]
	public const str PromptBusy = "This session already has a prompt in progress.";

	[Doc("提示內容裡沒有可用的內容塊時給的原因。")]
	public const str EmptyPrompt = "The prompt must contain at least one non-empty text or image block.";

	[Doc("參數型別不對或缺失時的通用說法; 具體缺哪一個會接在後面。")]
	public const str ParamPrefix = "Invalid parameter: ";

	[Doc("model 配置選項在客戶端顯示的名字。")]
	public const str ModelOptionName = "Model";

	[Doc("宿主沒有配置任何模型時, model 選項的說明文字。")]
	public const str ModelNotConfigured = "No model is configured on the host; set `Model` or `Models` in the config.";
}
