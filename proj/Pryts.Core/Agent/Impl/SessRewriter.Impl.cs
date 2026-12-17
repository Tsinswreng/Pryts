namespace Pryts.Core.Agent;

using Pryts.Core.Session;

// 實現文件：只放 SessRewriter 的函數實現，聲明見 SessRewriter.cs。

public partial class SessRewriter {
	public partial SessRewriter(ISessionStore Store) {
		this.Store = Store;
	}

	public partial async Task TruncateBefore(str SessId, str BeforeEvId, CT Ct) {
		var Ok = await Store.TruncateBefore(SessId, BeforeEvId, Ct);
		if (!Ok) {
			// 舊版這裏回退成拋「找不到事件」; 集中到鍵之後由 AgentArgErr 承載。
			throw AgentErr.Arg(KeysErr.Agent.EvNotFound__, AgentMsgs.EvNotFound, BeforeEvId);
		}
	}

	public partial async Task RemoveTurn(str SessId, str TurnStartEvId, CT Ct) {
		// 1: 先定位界線（含型別校驗）, 再刪; 邊界找不到時掃描階段就拋。
		var To = await FindTurnEnd(SessId, TurnStartEvId, Ct);
		// 2: 刪到界線（含）。掃描與刪除之間理論上有新增事件的窗口,
		//    但引擎在呼叫前已等在跑的輪收尾, 實務上沒有併發寫入者。
		var Ok = await Store.DeleteRange(SessId, TurnStartEvId, To, Ct);
		if (!Ok) {
			throw AgentErr.Arg(KeysErr.Agent.EvNotFound__, AgentMsgs.EvNotFound, TurnStartEvId);
		}
	}

	private partial async Task<str> FindTurnEnd(str SessId, str TurnStartEvId, CT Ct) {
		// 1: 流式掃, 不把整份日誌留在記憶體。
		var FoundStart = false;
		str? LastInTurn = null;
		str? LastEvId = null;
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			if (!FoundStart) {
				if (Ev.Id != TurnStartEvId) {
					continue;
				}
				// 2: 找到 id 還不夠: 它必須真的是某一輪的開始, 否則是呼叫方理解錯了。
				if (Ev.Type != ESessEvType.TurnStart) {
					throw AgentErr.Arg(KeysErr.Agent.NotTurnStart__, AgentMsgs.NotTurnStart, TurnStartEvId);
				}
				FoundStart = true;
				LastEvId = Ev.Id;
				continue;
			}

			// 3: 下一個 TurnStart 先到: 這一輪到此爲止, 不吃掉下一輪。
			if (Ev.Type == ESessEvType.TurnStart) {
				break;
			}
			LastEvId = Ev.Id;
			if (Ev.Type == ESessEvType.TurnEnd) {
				LastInTurn = Ev.Id;
				break;
			}
		}
		if (!FoundStart) {
			throw AgentErr.Arg(KeysErr.Agent.EvNotFound__, AgentMsgs.EvNotFound, TurnStartEvId);
		}
		// 4: 刪到 TurnEnd（若找到）、或日誌尾的最後一條、或 TurnStart 本身。
		return LastInTurn ?? LastEvId ?? TurnStartEvId;
	}
}
