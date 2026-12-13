namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

[Doc("""
待辦清單的一項：只給界面顯示，不做編輯。

*為何與 VmChatTodoItem 分開*: 這一層是「解析結果」，沒有通知也不需要通知；
真正綁到控件的是 VmChatTodoItem。分開之後解析器可以單獨測。
""")]
public class TodoEntry {
	[Doc("待辦文字。")]
	public str Text { get; set; } = "";

	[Doc("是否已完成。")]
	public bool Done { get; set; }
}

[Doc("""
`SessEv.TodoJson` 的唯讀解析器。

*格式*: `[{"text":"…","done":true}, …]`，由待辦工具寫出。
*為何用 `JsonDocument` 而不用反序列化*: 本專案是 NativeAOT，反射式反序列化會被裁剪；
這裡只有兩個欄位，逐欄位讀比為它多養一個源生成上下文便宜。
*壞資料不拋*: 日誌可能被截斷或來自舊版工具；解析失敗就當作沒有待辦，只留一條警告。
""")]
public static partial class TodoJsonReader {
	[Doc($$"""
	解析待辦清單。
	#Prm[{{nameof(Json)}}][事件裡的 {{nameof(Pryts.Core.Session.SessEv.TodoJson)}}；null 或空字串視為空清單。]
	#Rtn[依原順序的待辦項；解析失敗時是空清單。]
	""")]
	public static partial IList<TodoEntry> Parse(str? Json);
}
