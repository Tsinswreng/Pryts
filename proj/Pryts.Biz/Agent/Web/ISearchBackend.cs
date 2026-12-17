namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc($$"""
網頁搜尋後端的策略接口: 拿關鍵詞, 回結果清單。

*為何要留這個切換點*: 目前唯一的後端是解析 DuckDuckGo 的 HTML 結果頁——
免金鑰免配額, 但頁面改版即壞。有了接口, 換後端(官方 API、另一家引擎、
自建代理)時只需再實現一個類並在裝配處換綁, 工具與抓取器都不動。

*為何在 Web 域內部而不進配置鍵族*: 後端選擇目前沒有使用者可見的需求
(只有一個實現), 先以接口形式留擴展點; 真要暴露成配置項時再接
KeysAppCfg 的鍵(鍵檔案歸配置域管), 裝配層讀鍵選實現即可, 接口不用改。

*契約邊界*: 實現負責整個「取結果頁→解析→還原絕對網址」的流程;
逾時、大小上限等抓取策略由實現內部使用的 {{nameof(SvcWebFetch)}} 承擔。
""")]
public interface ISearchBackend{
	[Doc($$"""
	搜尋一次。
	#Prm[{{nameof(Query)}}][關鍵詞; 空白由實現自行處理(回空結果或錯誤)。]
	#Prm[{{nameof(Limit)}}][最多回幾條。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[成功帶結果(可能為空), 失敗帶分類與訊息。]
	""")]
	Task<WebSearchResult> SearchAsync(str Query, i32 Limit, CT Ct);
}
