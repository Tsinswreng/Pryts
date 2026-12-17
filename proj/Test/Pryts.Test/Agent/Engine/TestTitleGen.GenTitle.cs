namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

// 本分片: 標題生成的各條路徑。
public partial class TestTitleGen {

	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterGenTitle();

	[Doc("首輪正常結束後生成標題並寫回中繼資料。")]
	public partial Task<nil> Title_FirstTurn_GeneratesAndSaves(obj? O);

	[Doc("第二輪已結束（日誌有兩個 TurnEnd）時跳過——數到第二個 TurnEnd 即停的早停路徑。")]
	public partial Task<nil> Title_SecondTurn_Skips(obj? O);

	[Doc("模型回空白內容時當作生成失敗, 標題保持爲空。")]
	public partial Task<nil> Title_EmptyOutput_KeepsEmpty(obj? O);

	[Doc("模型以 Error 片段報錯時回 null, 不拋、不寫標題。")]
	public partial Task<nil> Title_ModelError_ReturnsNull(obj? O);

	[Doc("會話已有標題時不再呼叫模型。")]
	public partial Task<nil> Title_HasTitle_NoModelCall(obj? O);

	[Doc("會話級選了模型時, 標題請求用會話的模型而非全域默認。")]
	public partial Task<nil> Title_UsesSessionModel(obj? O);
}
