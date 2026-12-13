namespace Pryts.Test.Agent.Acp.Fakes;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
假的會話持久化層: 只把東西放在記憶體裡的清單/字典。

*只實作 ACP 會用到的語義*: `List` 回最近活動倒序、`Get` 找不到回 null;
日誌的讀寫留著簽名, 測試端到端時用不到。
""")]
public partial class FakeSessionStore : ISessionStore {
	[Doc("已建立的會話中繼資料; 索引 0 是最近活動的。")]
	public IList<SessMeta> Metas { get; } = [];

	[Doc("會話 id → 事件日誌。")]
	public IDictionary<str, IList<SessEv>> Evs { get; } = new Dictionary<str, IList<SessEv>>(StringComparer.Ordinal);

	[Doc("""
	#See[{{nameof(ISessionStore.Create)}}]
	""")]
	public partial Task<SessMeta> Create(SessMeta Meta, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.List)}}]
	""")]
	public partial Task<IList<SessMeta>> List(CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.Get)}}]
	""")]
	public partial Task<SessMeta?> Get(str SessId, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.UpdateMeta)}}]
	""")]
	public partial Task UpdateMeta(SessMeta Meta, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.Delete)}}]
	""")]
	public partial Task Delete(str SessId, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.Append)}}]
	""")]
	public partial Task Append(str SessId, SessEv Ev, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.Read)}}]
	""")]
	public partial IAsyncEnumerable<SessEv> Read(str SessId, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.AppendAttachments)}}]
	""")]
	public partial Task<IList<AttachmentRef>> AppendAttachments(str SessId, IList<ImgIn> Images, CT Ct);

	[Doc("""
	#See[{{nameof(ISessionStore.ReadAttachment)}}]
	""")]
	public partial Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct);

	[Doc("附件 id → 所屬會話 id; 刪會話時據此清掉它的附件。")]
	public IDictionary<str, str> AttachmentOwners { get; } = new Dictionary<str, str>(StringComparer.Ordinal);

	[Doc("存進來的圖片內容: 附件 id → 原圖。假的落地層只需要這一份。")]
	public IDictionary<str, ImgIn> Attachments { get; } = new Dictionary<str, ImgIn>(StringComparer.Ordinal);

	[Doc("附件 id 的序號; 每寫一張圖加一。")]
	i64 _AttachmentSeq;
}
