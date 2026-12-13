namespace Pryts.Biz.Agent.Web;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
按網址取回正文的工具({{nameof(WebToolNames.Fetch)}})。

*輸出形態*: 先三行中繼資料(`[url]`、`[status]`、`[content-type]`), 空一行, 再接純文本。
模型要引用來源時, 引用的是 `[url]` 那一行, 不是它自己猜的位址。

*HTML 轉純文本*: `script`／`style` 丟棄, 區塊分段, 連結展開成 `文字 (URL)`;
`text/plain` 原樣返回。

*權限*: 本工具只讀網路, 不寫本地也不起進程, 故只讀模式一律放行。
""")]
public partial class ToolWebFetch : ITool{
	[Doc("共用的抓取器; 由容器注入單例。")]
	public SvcWebFetch Fetch {get;set;}

	[Doc("構造子; 抓取器要與搜尋工具共用同一個實例。")]
	public partial ToolWebFetch(SvcWebFetch Fetch);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new(){
		Name = WebToolNames.Fetch,
		Description = """
			Fetch a web page and return its readable text. Only absolute http/https URLs are accepted; redirects are followed (at most 10) and the final URL is reported. Accepted content types are `text/*`, `application/json`, `application/xml` and `application/xhtml+xml`; a missing Content-Type, binary content, non-2xx statuses, DNS failures, timeouts and responses larger than 2 MiB are reported as errors. HTML is converted to readable text; other types are returned verbatim. The output starts with `[url]`, `[status]` and `[content-type]` lines, then a blank line, then the page text. In HTML, `<script>`/`<style>` are dropped, block elements become paragraphs, and links are expanded as `text (URL)`. Output text is capped at 200,000 characters. Allowed in read-only permission mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "url": {
			      "type": "string",
			      "description": "Absolute http or https URL to fetch."
			    }
			  },
			  "required": ["url"]
			}
			""",
	};

	[Doc("執行一次抓取。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
