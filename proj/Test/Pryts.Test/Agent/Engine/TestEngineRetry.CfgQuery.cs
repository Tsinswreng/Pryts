namespace Pryts.Test.Agent.Engine;

using Tsinswreng.CsTreeTest;

// 本分片: 工作目錄切換、最後用戶訊息定位、在跑輪查詢、圖片能力回絕。
public partial class TestEngineRetry {

	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterCfgAndQuery();

	[Doc("SetCwd 更新中繼資料並追加帶新 Cwd 的 CfgChange 事件; 同值不記事件。")]
	public partial Task<nil> SetCwd_WritesCfgChangeEv(obj? O);

	[Doc("FindLastUserMsg 給出最後一條用戶訊息與其前一條事件 id; 無用戶訊息回 null。")]
	public partial Task<nil> FindLastUserMsg_LocatesForFork(obj? O);

	[Doc("IsTurnRunning 反映輪的佔位狀態: 跑時真、結束後假。")]
	public partial Task<nil> IsTurnRunning_TracksOccupancy(obj? O);

	[Doc("模型目錄說不支援圖片時, 帶圖提示在入口就被回絕（鍵 Agent/ModelNoImages）。")]
	public partial Task<nil> ImageCap_RejectedBeforeRequest(obj? O);
}
