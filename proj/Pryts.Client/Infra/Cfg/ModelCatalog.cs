namespace Pryts.Client.Infra.Cfg;

using Tsinswreng.CsCore;

[Doc("一個可選的模型。")]
public class ModelEntry{
	[Doc("模型 id; 送給供應商的 `model` 欄位。")]
	public str Id {get;set;} = "";

	[Doc("顯示名稱; 界面下拉用。空串表示直接顯示 id。")]
	public str Name {get;set;} = "";
}

[Doc($$"""
模型清單(`KeysAppCfg.Models`)的解析。

*為何放在 Client/Infra/Cfg*: 鍵族屬於客戶端契約; 解析放在它旁邊,
界面與無界面入口都能共用同一份規則, 不必各自再寫一次 `JsonDocument`。

*容錯*: 壞 JSON、根不是陣列、非物件項目都只記警告並跳過——模型清單壞掉時,
界面應該提示使用者重新設定, 而不是讓應用起不來。
""")]
public static partial class ModelCatalog{
	[Doc($$"""
	解析模型清單。
	#Prm[Json][`KeysAppCfg.Models` 的值; 空串或 `[]` 表示未配置。]
	#Rtn[模型清單; 內容不合法時為空清單(已記警告)。]
	""")]
	public static partial IList<ModelEntry> Parse(str Json);
}
