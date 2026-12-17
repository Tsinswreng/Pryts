namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc($$"""
一個模型的能力聲明（審查需-1, 中立形狀照 {{nameof(AgentCfg)}} 的先例）。

*為何在 Core 再立一份而不是直接用配置域的 ModelEntry*: ModelCatalog 落在客戶端程序集
（Pryts.Client）, 而引擎在 Core——依賴方向是 Client→Core, 反過來引用會毀掉分層。
故由宿主在裝配時把配置域的模型條目映射成這個中立型別, 引擎只認它。
欄位語義與配置域的模型條目一一對應（SupportsTools 默認真、其餘默認假）。
""")]
public class ModelCap{
	[Doc("模型 id; 與請求裡的模型名一致。")]
	public str Id {get;set;} = "";

	[Doc("上下文窗口大小（token）; 未知為 0。")]
	public i64 ContextWindow {get;set;}

	[Doc("是否支援工具調用。不支援時引擎不附工具聲明。")]
	public bool SupportsTools {get;set;} = true;

	[Doc("是否支援圖片輸入。不支援時帶圖片的提示會被明確回絕。")]
	public bool SupportsImages {get;set;}

	[Doc("是否支援思考內容（reasoning）。接入層據此決定是否回寫 reasoning 欄位。")]
	public bool SupportsThinking {get;set;}
}

[Doc($$"""
模型能力的查詢來源（審查需-1）。

*為何可空地注入*: 引擎側所有消費都以「查不到＝不知道能力」處理——
不知道就維持現狀（不過濾工具、不拒圖片）, 這樣未接目錄的精簡裝配（測試、舊宿主）行爲不變。
宿主接上後, 引擎的行爲自動收緊。
""")]
public interface IModelCapSrc{
	[Doc($$"""
	按模型名查能力。
	#Rtn[能力聲明; 目錄裡沒有這個模型時回 null（視爲能力未知）。]
	""")]
	ModelCap? Find(str Model);
}
