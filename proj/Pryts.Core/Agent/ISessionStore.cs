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

	[Doc($$"""
	更新會話的中繼資料(標題、模型選擇等)。
	*只改元資料不追加事件*: 標題不是模型可見的事實, 不必進日誌。
	#Prm[{{nameof(Meta)}}][新的中繼資料; 以 {{nameof(SessMeta.Id)}} 定位。]
	""")]
	Task UpdateMeta(SessMeta Meta, CT Ct);

	[Doc("追加一條事件, 並更新會話的活動時刻。")]
	Task Append(str SessId, SessEv Ev, CT Ct);

	[Doc($$"""
	一次追加一批事件（審查效-4, Fork 批量複製用）。

	*契約*: 清單按序全部落盤; 實現應只開一次檔、逐行寫入，
	原子性與 {{nameof(Append)}} 一致（單次寫入要麼全成功要麼全不落）。
	空清單是空操作。活動時刻取最後一條事件的時間。
	*默認實現*: 逐條呼叫 {{nameof(Append)}}——正確但無原子性、每條開銷一次;
	真正的批量實現（單檔單鎖）由存儲實現覆寫。
	#Throw[與 {{nameof(Append)}} 相同。]
	""")]
	Task AppendBatch(str SessId, IList<SessEv> Evs, CT Ct) {
		return AppendBatchFallback(this, SessId, Evs, Ct);
	}

	[Doc("AppendBatch 的默認退化：逐條 Append（見 AppendBatch 的取捨說明）。")]
	static async Task AppendBatchFallback(ISessionStore z, str SessId, IList<SessEv> Evs, CT Ct) {
		foreach (var Ev in Evs) {
			Ct.ThrowIfCancellationRequested();
			await z.Append(SessId, Ev, Ct);
		}
	}

	[Doc($$"""
	刪除一個會話: 日誌、元資料、附件與溢出檔一併移除。
	*不可逆*: 契約只有刪除, 沒有軟刪除; 呼叫方要先取得人確認。
	#Throw[{{nameof(System.IO.IOException)}}][檔案被佔用或權限不足時; 不靜默當成刪掉了。]
	""")]
	Task Delete(str SessId, CT Ct);

	[Doc($$"""
	把事件日誌截斷到指定事件之前: 該事件與其後的所有事件都移除。

	*為何在存儲層*: 「重寫日誌」必須是原子的(先寫暫存檔再替換), 且要與 {{nameof(Append)}}
	共用同一把寫鎖; 若由呼叫方先讀全部事件再整份寫回, 中途的追加會遺失。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(EvId)}}][分界事件; 保留它之前的事件, 它自己也會被移除。]
	#Rtn[確實截斷了為真; 找不到該事件時為假(日誌不變)。]
	#Throw[{{nameof(ArgumentException)}}][會話 id 不是合法 ULID 時。]
	""")]
	Task<bool> TruncateBefore(str SessId, str EvId, CT Ct) {
		throw new NotSupportedException("This session store does not support journal rewriting.");
	}

	[Doc($$"""
	移除一段事件(含頭尾)。

	*用途*: 刪掉一整輪(從 TurnStart 到對應 TurnEnd), 含其中的工具事件。
	*原子性*: 與 {{nameof(Append)}} 共用寫鎖, 先寫暫存檔再替換; 不把事件留在記憶體再整份寫回。

	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(FromEvId)}}][要移除的第一條事件。]
	#Prm[{{nameof(ToEvId)}}][要移除的最後一條事件; null 表示刪到日誌結尾。]
	#Rtn[確實移除了為真; 頭或尾事件不存在時為假(日誌不變)。]
	#Throw[{{nameof(ArgumentException)}}][會話 id 不是合法 ULID 時。]
	""")]
	Task<bool> DeleteRange(str SessId, str FromEvId, str? ToEvId, CT Ct) {
		throw new NotSupportedException("This session store does not support journal rewriting.");
	}

	[Doc("按寫入順序讀出一個會話的全部事件。")]
	IAsyncEnumerable<SessEv> Read(str SessId, CT Ct);

	[Doc($$"""
	把本輪的輸入圖片寫進會話目錄的 attachments/ 下, 回傳可直接放進事件的引用。
	*為何在存儲層*: 圖片內容要落盤, 而引擎所在的核心層不做檔案 IO。
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(Images)}}][本輪輸入的圖片。]
	#Rtn[與輸入同序的引用清單。]
	""")]
	Task<IList<AttachmentRef>> AppendAttachments(str SessId, IList<Llm.ImgIn> Images, CT Ct);

	[Doc($$"""
	按引用讀回圖片內容。
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(Ref)}}][事件裡記的引用。]
	#Throw[{{nameof(System.IO.FileNotFoundException)}}][檔案缺失時; 不靜默丟圖, 讓歷史投影失敗得看得見。]
	""")]
	Task<Llm.ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct);
}
