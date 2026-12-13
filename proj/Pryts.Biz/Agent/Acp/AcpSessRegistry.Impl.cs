namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("{{nameof(AcpSessRegistry)}} 的實現。")]
public partial class AcpSessRegistry {
	public partial void Add(AcpSession Sess) {
		// 1: 已存在就原地刷新中繼資料, 保留正在跑的輪——resume 一個活躍會話不該把輪掐掉。
		lock (_Lock) {
			if (_Map.TryGetValue(Sess.SessId, out var Old)) {
				Old.Cwd = Sess.Cwd;
				Old.Title = Sess.Title;
				Old.Model ??= Sess.Model;
				return;
			}
			_Map[Sess.SessId] = Sess;
		}
	}

	public partial AcpSession? Find(str SessId) {
		// 1: 一律走鎖; 字典本身不是執行緒安全的。
		lock (_Lock) {
			return _Map.TryGetValue(SessId, out var Sess) ? Sess : null;
		}
	}

	public partial AcpSession? Remove(str SessId) {
		// 1: 取出來再刪, 呼叫方可能要對被移除的會話做收尾(取消在跑的輪)。
		lock (_Lock) {
			if (!_Map.Remove(SessId, out var Sess)) {
				return null;
			}
			return Sess;
		}
	}

	public partial IList<AcpSession> Snapshot() {
		// 1: 複製一份再回; 之後即使有會話被移除也不影響遍歷。
		lock (_Lock) {
			return [.. _Map.Values];
		}
	}

	public partial bool TryBeginTurn(str SessId, CancellationTokenSource Cts) {
		lock (_Lock) {
			// 1: 會話必須還在本連線手上。
			if (!_Map.TryGetValue(SessId, out var Sess)) {
				return false;
			}
			// 2: 已有在跑的輪就拒絕; 這是 ACP 對一個會話一次一輪的要求。
			if (Sess.TurnCts is not null) {
				return false;
			}
			Sess.TurnCts = Cts;
			return true;
		}
	}

	public partial void EndTurn(str SessId, CancellationTokenSource Cts) {
		lock (_Lock) {
			// 1: 只清自己那一個; 舊輪收尾時新輪可能已經開始。
			if (_Map.TryGetValue(SessId, out var Sess) && ReferenceEquals(Sess.TurnCts, Cts)) {
				Sess.TurnCts = null;
			}
		}
	}
}
