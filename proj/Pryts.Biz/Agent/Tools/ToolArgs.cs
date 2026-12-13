namespace Pryts.Biz.Agent.Tools;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
工具參數的 JSON 讀取器。

*為何自己解析*：模型給的 ArgsJson 是原始字串，可能不是合法 JSON、可能少參數、
可能型別不對。這些都屬於「可預期的失敗」，要轉成清楚的錯誤訊息回填，
不能讓 JsonException 逃出工具邊界。

*用法*：`using var A = ToolArgs.TryParse(...)`，先檢查 null，
再逐個 `TryGetXxx`；任何一個回 false 就把 Err 包成失敗結果。

*空字串*：視同空物件 `{}`。模型不帶參數時常給空串，
若當成 JSON 解析錯會讓「必填參數」的提示變得難以理解。

*型別轉換*：整數只接受 JSON 整數（`1`），不接受 `1.0` 或 `"1"`。
寬鬆轉換會讓模型以為參數生效，實際上值被悄悄改掉。
""")]
public sealed partial class ToolArgs : IDisposable {
	[Doc("解析後的 JSON 文件；由本對象持有並在 Dispose 時釋放。")]
	JsonDocument? _Doc;

	[Doc("解析後的根元素；必須是 JSON 物件。")]
	JsonElement _Root;

	[Doc($$"""
	解析參數 JSON。
	#Prm[{{nameof(ArgsJson)}}][模型給的原始 JSON；空或全空白視同 `{}`。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[讀取器；解析失敗或根不是物件時回 null。]
	""")]
	public static partial ToolArgs? TryParse(str ArgsJson, out str? Err);

	[Doc($$"""
	讀必填字串。
	#Prm[{{nameof(Name)}}][參數名，同時用於錯誤訊息。]
	#Prm[{{nameof(Value)}}][讀到的值；失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[是否成功。]
	""")]
	public partial bool TryGetStr(str Name, out str Value, out str? Err);

	[Doc("讀可選字串；缺省或 JSON null 時回 null 且不報錯。")]
	public partial bool TryGetOptStr(str Name, out str? Value, out str? Err);

	[Doc("讀整數；缺省時用調用方給的默認值。")]
	public partial bool TryGetI64(str Name, i64 Dflt, out i64 Value, out str? Err);

	[Doc("讀可選整數；缺省或 JSON null 時回 null 且不報錯。")]
	public partial bool TryGetOptI64(str Name, out i64? Value, out str? Err);

	[Doc("讀布林；缺省時用調用方給的默認值。")]
	public partial bool TryGetBool(str Name, bool Dflt, out bool Value, out str? Err);

	[Doc("讀必填的 JSON 陣列；元素由調用方自行解析。")]
	public partial bool TryGetArray(str Name, out JsonElement Value, out str? Err);

	[Doc("讀可選的 JSON 陣列；缺省或 JSON null 時回 null 且不報錯。")]
	public partial bool TryGetOptArray(str Name, out JsonElement? Value, out str? Err);

	[Doc("讀可選的字串陣列；缺省或 JSON null 時回空清單。")]
	public partial bool TryGetOptStrList(str Name, out IList<str> Value, out str? Err);

	[Doc("釋放底層的 JSON 文件。")]
	public partial void Dispose();
}
