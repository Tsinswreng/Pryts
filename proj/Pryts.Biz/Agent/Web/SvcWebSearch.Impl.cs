//Impl: 聲明見 SvcWebSearch.cs。
namespace Pryts.Biz.Agent.Web;

public partial class SvcWebSearch{
	public partial SvcWebSearch(SvcWebFetch Fetch){
		// 相容既有裝配: 沒指定策略時用默認後端。
		Backend = new SearchBackendDdg(Fetch);
	}

	public partial SvcWebSearch(ISearchBackend Backend){
		this.Backend = Backend;
	}

	public partial Task<WebSearchResult> SearchAsync(str Query, i32 Limit, CT Ct){
		// 門面只轉發; 空關鍵詞、上限、錯誤分類的語義都在後端策略裏。
		return Backend.SearchAsync(Query, Limit, Ct);
	}
}
