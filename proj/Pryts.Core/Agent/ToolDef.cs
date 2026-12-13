namespace Pryts.Core.Tools;

using Tsinswreng.CsCore;

[Doc("""
暴露給模型的工具聲明。

*為何參數用原始 JSON Schema 字串*: 各家模型協議收的就是這份 JSON, 自己再包一層型別只是搬運;
而工具自己解析參數時也不需要它。保持原樣最短。
""")]
public class ToolDef{
	[Doc("工具名。模型用它調用, 全域唯一。")]
	public str Name {get;set;} = "";
	[Doc("給模型看的說明。寫清楚它能做甚麼、邊界在哪。")]
	public str Description {get;set;} = "";
	[Doc("參數的 JSON Schema 字串。")]
	public str ParamsSchemaJson {get;set;} = "{\"type\":\"object\",\"properties\":{}}";
}
