namespace Pryts.Core.Agent;

using System.Collections.Concurrent;
using System.Threading.Channels;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
會話事件的進程內廣播：{{nameof(IAgentSvc.Follow)}} 靠它拿到「訂閱之後」才發生的事件。

*為何要它*: 日誌在磁碟上，只看日誌就只能輪詢；界面要即時看到別處正在跑的會話，
必須有一個進程內的推送點。日誌仍是唯一真相，這裡只是把「剛追加的事件」轉發給訂閱者。

*為何每個訂閱者一條無界 Channel*: 界面渲染慢不該反過來卡住模型串流；
無界代表慢的訂閱者會積壓，但一輪的事件量很小（工具調用級別），可接受。
真要防積壓時再換有界＋丟棄策略，那是另一個決定。

*只廣播已提交事件*: 瞬時增量不進日誌、也不進這裡；它們只走 {nameof(IAgentEvSink.OnDelta)}。
""")]
public class SessEvFollowHub {
	[Doc("每個會話的訂閱者清單；讀多寫少，用併發字典＋鎖保護清單本身。")]
	readonly ConcurrentDictionary<str, List<Channel<SessEv>>> _Subs = new();

	[Doc($$"""
	為某個會話新增一個訂閱者；呼叫方負責在結束時 {{nameof(Unsubscribe)}}。

	*為何要重試*: {{nameof(Unsubscribe)}} 會在清單變空時把整個字典項移除；
	若這裡「拿到清單 → 對方移除 → 我們才加進去」，新訂閱者就掛在一份已經不在字典裡的清單上，
	永遠收不到事件。故加入後再確認清單仍是字典裡那一份，不是就退回去重來。
	""")]
	public ChannelReader<SessEv> Subscribe(str SessId, out Channel<SessEv> Ch) {
		var NewCh = System.Threading.Channels.Channel.CreateUnbounded<SessEv>(
			new UnboundedChannelOptions {
				// 單一讀者是 Follow 的消費者；多寫者是可能同時追加事件的幾個旁路。
				SingleReader = true,
				SingleWriter = false,
			}
		);
		while (true) {
			var List = _Subs.GetOrAdd(SessId, _ => []);
			lock (List) {
				List.Add(NewCh);
			}
			// 1: 字典裡還是同一份清單才算掛上；否則撤回並重試。
			if (_Subs.TryGetValue(SessId, out var Cur) && ReferenceEquals(Cur, List)) {
				break;
			}
			lock (List) {
				List.Remove(NewCh);
			}
		}
		Ch = NewCh;
		return NewCh.Reader;
	}

	[Doc($$"""
	移除訂閱者；重複移除是空操作，故 {{nameof(IAgentSvc.Follow)}} 的 finally 不必自己判重。

	*為何要在清單變空時移除字典項*: 否則每個跟隨過的會話都留下一份空清單，
	長時間執行的行程會累積出「只增不減」的字典項(每個會話一條)。
	*如何避免與 {{nameof(Subscribe)}} 競態*: 只移除「值仍是剛剛鎖住的那一份」的項，
	且只在鎖內確認清單為空；新訂閱者由 {{nameof(Subscribe)}} 的重試邏輯兜住。
	""")]
	public void Unsubscribe(str SessId, Channel<SessEv> Ch) {
		if (!_Subs.TryGetValue(SessId, out var List)) {
			return;
		}
		var Empty = false;
		lock (List) {
			List.Remove(Ch);
			Empty = List.Count == 0;
		}
		// 1: 只有「這個會話的清單」確實空了才移除，且只移除這一份值。
		if (Empty) {
			_Subs.TryRemove(new KeyValuePair<str, List<Channel<SessEv>>>(SessId, List));
		}
		Ch.Writer.TryComplete();
	}

	[Doc("把一條已提交事件轉發給該會話的所有訂閱者。")]
	public void Publish(str SessId, SessEv Ev) {
		if (!_Subs.TryGetValue(SessId, out var List)) {
			return;
		}
		// 先複製一份再寫：Publish 不該持鎖呼叫 TryWrite，避免與退訂互相等待。
		Channel<SessEv>[] Snapshot;
		lock (List) {
			Snapshot = [.. List];
		}
		foreach (var Ch in Snapshot) {
			// 無界 Channel 的 TryWrite 不會失敗；訂閱者已退訂時也只是寫進一條沒人讀的管道。
			Ch.Writer.TryWrite(Ev);
		}
	}
}
