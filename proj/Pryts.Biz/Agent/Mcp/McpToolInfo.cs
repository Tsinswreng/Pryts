namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
`tools/list` 回報的一個工具。

*Schema 原樣透傳*: {{nameof(InputSchemaJson)}} 是伺服器給的原始 JSON 字串,
本層不解析也不改寫; 包的 {{nameof(Pryts.Core.Tools.ToolDef)}} 直接帶它給模型。
""")]
public class McpToolInfo{
	[Doc("工具名; 只在該伺服器內唯一, 掛進註冊表時要加伺服器前綴。")]
	public str Name {get;set;} = "";

	[Doc("工具說明; 伺服器沒給時為空串。")]
	public str Description {get;set;} = "";

	[Doc("參數的 JSON Schema 原始字串。")]
	public str InputSchemaJson {get;set;} = "{\"type\":\"object\",\"properties\":{}}";
}
