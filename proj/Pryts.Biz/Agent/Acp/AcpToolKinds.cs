namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
ACP 的工具分類。

*為什麼要自己一個枚舉*: 協議的 `kind` 只有固定的幾個值, 但本端的
{{nameof(Pryts.Core.Tools.ToolDef)}} 沒有分類欄位(它只有名字、說明、參數 schema)。
把「名字 → 分類」抽成一個純函數, 客戶端看到的圖示與權限判定才有單一來源。
未知的名字一律歸 {{nameof(Other)}}, 不猜。
""")]
public enum EAcpToolKind {
	[Doc("讀取檔案或資料。")]
	Read,
	[Doc("修改檔案或內容。")]
	Edit,
	[Doc("刪除檔案或資料。")]
	Delete,
	[Doc("移動或重新命名。")]
	Move,
	[Doc("搜尋資訊。")]
	Search,
	[Doc("執行命令或程式。")]
	Execute,
	[Doc("內部推理或規劃。")]
	Think,
	[Doc("取得外部資料。")]
	Fetch,
	[Doc("其他; 未知工具都歸這裡。")]
	Other,
}

[Doc("""
工具名與 ACP 工具分類之間的映射。

*為何靠名字*: 契約層的 {{nameof(Pryts.Core.Tools.ToolDef)}} 沒有 kind 欄位,
在不改契約的前提下, 名字是唯一可用的依據。規則寫在實現裡並有測試固定住,
將來給 ToolDef 加 kind 時, 只需改這一個地方。
""")]
public static partial class AcpToolKinds {
	[Doc("""
	由工具名推斷分類。

	#Prm[Name][工具名; null 或空字串視為未知]
	#Rtn[分類; 認不出來回 {{nameof(EAcpToolKind.Other)}}]
	""")]
	public static partial EAcpToolKind FromToolName(str? Name);

	[Doc("""
	分類轉協議上的字串。

	#Prm[Kind][分類]
	#Rtn[ACP ToolKind 的取值]
	""")]
	public static partial str ToWire(EAcpToolKind Kind);
}
