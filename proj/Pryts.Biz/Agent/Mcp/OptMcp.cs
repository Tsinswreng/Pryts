namespace Pryts.Biz.Agent.Mcp;

using Tsinswreng.CsCore;

[Doc("""
MCP 客戶端的可調參數。

*為何獨立成選項類*: 逾時與客戶端身分是實現策略, 不是協議的一部分;
換傳輸方式或調策略時不必改介面。
""")]
public class OptMcp{
	[Doc("單次請求(initialize／tools/list／tools/call)的逾時。")]
	public TimeSpan RequestTimeout {get;set;} = TimeSpan.FromSeconds(60);

	[Doc("關閉子進程時等它自己退出的時間; 逾時就強殺整棵進程樹。")]
	public TimeSpan ShutdownTimeout {get;set;} = TimeSpan.FromSeconds(2);

	[Doc("initialize 時報給伺服器的客戶端名稱。")]
	public str ClientName {get;set;} = "Pryts";

	[Doc("initialize 時報給伺服器的客戶端版本。")]
	public str ClientVersion {get;set;} = "1.0.0";

	[Doc("工具名的前綴; 最終形如 `{前綴}__{伺服器}__{工具}`。")]
	public str ToolPrefix {get;set;} = "mcp";

	[Doc("工具名長度上限; 部分供應商限制 64。")]
	public i32 ToolNameMaxLen {get;set;} = 64;

	[Doc("保留伺服器 stderr 的最後幾行; 啟動失敗時附在錯誤訊息裡。")]
	public i32 StderrTailLines {get;set;} = 50;
}
