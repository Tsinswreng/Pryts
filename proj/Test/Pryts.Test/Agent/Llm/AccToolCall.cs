namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsCore;

[Doc("""
按 `ToolIndex` 累積之後的一次工具調用。

*為何要這個型別*: 串流給的是分片, 而「模型要求了哪幾次調用」要累積後才看得出來;
把它做成獨立型別, 斷言就不必在測試裡到處寫累積邏輯。
""")]
public class AccToolCall{
	[Doc("調用序號; 協議用它在分片之間配對。")]
	public i32 Index {get;set;}

	[Doc("調用標識; 回填結果時原樣帶回。")]
	public str Id {get;set;} = "";

	[Doc("工具名。")]
	public str Name {get;set;} = "";

	[Doc("累積後的完整參數 JSON。")]
	public str ArgsJson {get;set;} = "";
}
