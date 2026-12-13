namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
Web 工具名的唯一來源。

*為何集中*：同一個名字要同時出現在 {{nameof(Pryts.Core.Tools.ToolDef.Name)}}、模型回填的
{{nameof(Pryts.Core.Llm.ToolCall.Name)}} 與測試裏；寫成字面量時漏改一處只會在執行期
表現為「找不到工具」。與 `Pryts.Biz.Agent.Tools.ToolNames` 同一套約定。
""")]
public static class WebToolNames{
	[Doc("按網址取回正文。")]
	public const str Fetch = "web_fetch";

	[Doc("按關鍵詞搜尋網頁。")]
	public const str Search = "web_search";
}
