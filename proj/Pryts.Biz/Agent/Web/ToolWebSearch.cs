namespace Pryts.Biz.Agent.Web;

using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
按關鍵詞搜尋網頁的工具({{nameof(WebToolNames.Search)}})。

*輸出形態*: 每條結果三行——序號與標題、網址、摘要; 條與條之間空一行。
模型要點進去看時用第二行的網址。

*無金鑰*: 走 DuckDuckGo 的 HTML 端點, 不需要 API key 或配額。
端點在 {{nameof(OptWeb.SearchEndpoint)}}, 換供應商只改一處。

*權限*: 本工具只讀網路, 不寫本地也不起進程, 故只讀模式一律放行。
""")]
public partial class ToolWebSearch : ITool{
	[Doc("`limit` 未指定時的默認條數; 與 OptWeb.SearchLimit 的默認值保持一致。")]
	public const i32 DefaultLimit = 10;

	[Doc("共用的搜尋器; 由容器注入單例。")]
	public SvcWebSearch Search {get;set;}

	[Doc("構造子; 搜尋器持有共用的抓取器。")]
	public partial ToolWebSearch(SvcWebSearch Search);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new(){
		Name = WebToolNames.Search,
		Description = """
			Search the web with keywords and return titles, URLs and snippets. Uses the keyless DuckDuckGo HTML endpoint. `limit` defaults to 10 and is clamped to [1, 20]. Each result is printed as three lines: `<n>. <title>`, then the URL indented by three spaces, then the snippet indented by three spaces; snippets may be truncated by the provider. When nothing matches, the output says so explicitly. Network failures, non-2xx responses, timeouts and oversized responses are reported as errors. Allowed in read-only permission mode.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "query": {
			      "type": "string",
			      "description": "Keywords to search for."
			    },
			    "limit": {
			      "type": "integer",
			      "description": "Maximum number of results to return. Defaults to 10; clamped to [1, 20]."
			    }
			  },
			  "required": ["query"]
			}
			""",
	};

	[Doc("執行一次搜尋。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
