namespace Pryts.Test.Agent.Acp.Fakes;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(FakeSessionStore)}} 的實現。")]
public partial class FakeSessionStore {
	public partial Task<SessMeta> Create(SessMeta Meta, CT Ct) {
		// 1: 插到最前面: 語義上「剛建立的會話就是最近活動的」。
		Metas.Insert(0, Meta);
		// 2: 順手給它一份空日誌, Read 才不會因為找不到而拋。
		Evs[Meta.Id] = [];
		return Task.FromResult(Meta);
	}

	public partial Task<IList<SessMeta>> List(CT Ct) {
		// 1: 複製一份; 呼叫方不該改到本層的資料。
		return Task.FromResult<IList<SessMeta>>([.. Metas]);
	}

	public partial Task<SessMeta?> Get(str SessId, CT Ct) {
		// 1: 線性找就夠: 測試裡的會話數量是各位數。
		foreach (var Meta in Metas) {
			if (Meta.Id == SessId) {
				return Task.FromResult<SessMeta?>(Meta);
			}
		}
		return Task.FromResult<SessMeta?>(null);
	}

	public partial Task UpdateMeta(SessMeta Meta, CT Ct) {
		// 1: 原地換掉同一個 id 的那一筆; 找不到就補進去, 測試不在意嚴格性。
		for (var I = 0; I < Metas.Count; I++) {
			if (Metas[I].Id == Meta.Id) {
				Metas[I] = Meta;
				return Task.CompletedTask;
			}
		}
		Metas.Insert(0, Meta);
		return Task.CompletedTask;
	}

	public partial Task Delete(str SessId, CT Ct) {
		// 1: 中繼資料與事件日誌一起移除。
		for (var I = Metas.Count - 1; I >= 0; I--) {
			if (Metas[I].Id == SessId) {
				Metas.RemoveAt(I);
			}
		}
		Evs.Remove(SessId);
		// 2: 附件: 先找出屬於這個會話的附件 id, 再從兩份記錄裡移除。
		var Owned = new List<str>();
		foreach (var Pair in AttachmentOwners) {
			if (Pair.Value == SessId) {
				Owned.Add(Pair.Key);
			}
		}
		foreach (var Id in Owned) {
			AttachmentOwners.Remove(Id);
			Attachments.Remove(Id);
		}
		return Task.CompletedTask;
	}

	public partial Task Append(str SessId, SessEv Ev, CT Ct) {
		// 1: 不存在的會話直接建一份日誌; 測試不在意嚴格性。
		if (!Evs.TryGetValue(SessId, out var Log)) {
			Log = [];
			Evs[SessId] = Log;
		}
		Log.Add(Ev);
		return Task.CompletedTask;
	}

	public partial async IAsyncEnumerable<SessEv> Read(str SessId, [System.Runtime.CompilerServices.EnumeratorCancellation] CT Ct) {
		// 1: 沒有這個會話就回空流, 不拋。
		if (!Evs.TryGetValue(SessId, out var Log)) {
			yield break;
		}
		// 2: 逐條回放; 測試不會在中途取消。
		foreach (var Ev in Log) {
			await Task.CompletedTask;
			yield return Ev;
		}
	}

	public partial Task<IList<AttachmentRef>> AppendAttachments(str SessId, IList<ImgIn> Images, CT Ct) {
		// 1: 假的落地層: 用一個遞增序號當附件 id 的一部分, 引用只存相對路徑。
		var Refs = new List<AttachmentRef>(Images.Count);
		foreach (var Image in Images) {
			_AttachmentSeq++;
			var Id = $"att-{_AttachmentSeq}";
			// 2: 真實實現會照 MIME 決定副檔名; 這裡照做, 讓 RelPath 的形狀與真的一致。
			var Ext = Image.MediaType switch {
				"image/png" => ".png",
				"image/jpeg" => ".jpg",
				"image/webp" => ".webp",
				"image/gif" => ".gif",
				_ => ".bin",
			};
			// 3: 內容留在記憶體; 引用記相對路徑與解碼後大小(測試不看大小, 但欄位要有值)。
			Attachments[Id] = Image;
			AttachmentOwners[Id] = SessId;
			Refs.Add(new AttachmentRef {
				Id = Id,
				MediaType = Image.MediaType,
				RelPath = $"attachments/{Id}{Ext}",
				SizeBytes = System.Text.Encoding.UTF8.GetByteCount(Image.Base64),
			});
		}
		// 4: 與輸入同序回傳。
		return Task.FromResult<IList<AttachmentRef>>(Refs);
	}

	public partial Task<ImgIn> ReadAttachment(str SessId, AttachmentRef Ref, CT Ct) {
		// 1: 按附件 id 取回原圖; 缺失時照契約拋, 不靜默丟圖。
		if (Ref is null || !Attachments.TryGetValue(Ref.Id, out var Image)) {
			throw new FileNotFoundException($"Attachment \"{Ref?.Id}\" of session \"{SessId}\" was not found.");
		}
		return Task.FromResult(Image);
	}
}
