namespace Pryts.Core.Llm;

using Tsinswreng.CsCore;

[Doc("一張輸入圖片。Base64 與 MediaType 直接照模型協議的格式帶。")]
public class ImgIn{
	[Doc("例如 image/png。")]
	public str MediaType {get;set;} = "";
	[Doc("圖片的 Base64, 不含 data URL 前綴。")]
	public str Base64 {get;set;} = "";
}

[Doc("模型要求的一次工具調用。ArgsJson 是原始 JSON 字串, 由工具自己解析。")]
public class ToolCall{
	[Doc("模型給的調用標識, 回填工具結果時原樣帶回。")]
	public str Id {get;set;} = "";
	[Doc("工具名。")]
	public str Name {get;set;} = "";
	[Doc("參數的原始 JSON 字串。模型可能給出不合法或不合約定的內容, 由工具層校驗。")]
	public str ArgsJson {get;set;} = "";
}

[Doc("""
送給模型的一條訊息。

*為何用一個類而不是每種角色一個類*: 角色之間只差哪些欄位有意義, 而投影、序列化、日誌都按同一條路徑走。
欄位的有效組合見各欄位的註釋, 不在型別上強制, 以免投影時到處寫轉換。
""")]
public class LlmMsg{
	[Doc("角色, 決定下列哪些欄位有意義。")]
	public EMsgRole Role {get;set;}

	[Doc("文字內容。System／User／Assistant 用。")]
	public str? Text {get;set;}

	[Doc("思考內容。Assistant 用, 只在需要回放思考時填, 一般不送回去。")]
	public str? Thinking {get;set;}

	[Doc("輸入圖片。User 用。")]
	public IList<ImgIn>? Images {get;set;}

	[Doc("模型要求的工具調用。Assistant 用。")]
	public IList<ToolCall>? ToolCalls {get;set;}

	[Doc("工具結果對應的調用標識。Tool 用。")]
	public str? ToolCallId {get;set;}

	[Doc("工具名。Tool 用, 便於日誌與部分供應商要求。")]
	public str? ToolName {get;set;}

	[Doc("工具結果正文。Tool 用。")]
	public str? ToolContent {get;set;}

	[Doc("工具結果是否為失敗。Tool 用。")]
	public bool? IsToolError {get;set;}
}
