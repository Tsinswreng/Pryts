namespace Pryts.Core.Session;

using Tsinswreng.CsCore;

[Doc("""
會話日誌的持久化。

*只追加*: {{nameof(Append)}} 之外沒有寫入方法; 恢復靠重讀。
*實現放 Biz*: 契約層不認識檔案系統。
""")]
public interface ISessionStore{
	[Doc("建立一個會話並寫入首條 SessMeta 事件。")]
	Task<SessMeta> Create(SessMeta Meta, CT Ct);

	[Doc("按最近活動倒序列出會話。")]
	Task<IList<SessMeta>> List(CT Ct);

	[Doc("取單個會話的中繼資料; 不存在回 null。")]
	Task<SessMeta?> Get(str SessId, CT Ct);

	[Doc("追加一條事件, 並更新會話的活動時刻。")]
	Task Append(str SessId, SessEv Ev, CT Ct);

	[Doc("按寫入順序讀出一個會話的全部事件。")]
	IAsyncEnumerable<SessEv> Read(str SessId, CT Ct);
}
