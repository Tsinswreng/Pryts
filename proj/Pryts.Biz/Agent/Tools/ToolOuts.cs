namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc("""
建立 {{nameof(ToolOut)}} 的共用工廠。

*為何要有*：可預期的失敗要靠 `IsError = true` 回填給模型，而不是拋例外；
若各工具各自 `new ToolOut{...}`，漏設 IsError 的失誤不會被編譯器抓到。
本類把「成功」「失敗」兩種語義固定下來。

*消息語言*：這些文字直接給模型讀，故一律用英文；註釋仍用中文。
""")]
public static partial class ToolOuts {
	[Doc($$"""
	造一個成功的結果。
	#Prm[{{nameof(Content)}}][給模型看的正文，可為空字符串。]
	""")]
	public static partial ToolOut Ok(str Content);

	[Doc($$"""
	造一個失敗的結果。
	#Prm[{{nameof(Message)}}][給模型看的失敗原因；要寫清楚是哪個參數、期望甚麼。]
	""")]
	public static partial ToolOut Err(str Message);

	[Doc($$"""
	把過長的一行截斷，供讀檔與搜內容共用。

	*為何要截*：單行可能上百萬字符（壓縮過的 JS、單行 JSON），
	不截就會一次吃掉整個輸出預算，模型反而看不到其他行。

	#Prm[{{nameof(Line)}}][原始行。]
	#Prm[{{nameof(MaxChars)}}][允許保留的最大字符數；超出時附上截斷標記。]
	#Rtn[原行或截斷後的行。]
	""")]
	public static partial str TruncateLine(str Line, i32 MaxChars);
}
