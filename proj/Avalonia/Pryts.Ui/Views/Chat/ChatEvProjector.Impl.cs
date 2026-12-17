namespace Pryts.Ui.Views.Chat;

using Pryts.Core.Session;

// 實現文件：只放 ChatEvProjector 的函數實現，聲明見 ChatEvProjector.cs。
public partial class ChatEvProjector {
	public partial void Reset() {
		Seen.Clear();
		SeenOrder.Clear();
		AppliedIds.Clear();
		LastUserIdx = -1;
		ToolCards.Clear();
		Streaming = null;
		LastAssistant = null;
		CurTurnStartId = "";
		LastUserText = "";
		Trail.Clear();
	}

	public partial void CompactSeen() {
		// 收縮成滾動窗口：丟掉最舊的 id，只留最近 SeenKeepWindow 條。
		// 丟掉的條目即使再出現（理论上只有「回放過的舊事件被重送」這種損壞情況），
		// 也只會多顯示一條，代價遠小於長會話常駐一套全量 HashSet。
		while (SeenOrder.Count > SeenKeepWindow) {
			var Old = SeenOrder.Dequeue();
			Seen.Remove(Old);
		}
	}

	public partial str? PrefixOfLastUser() {
		if (LastUserIdx <= 0) {
			return null;
		}
		return AppliedIds[LastUserIdx - 1];
	}

	partial void AppendTrail(SessEv Ev) {
		// 滾動窗口：超上限丟最舊。RemoveAt(0) 是 O(n)，但 n 上限 500 且只在事件到達時做一次，
		// 比起無界增長的記憶體佔用，這個成本可以接受。
		if (Trail.Count >= MaxTrailEntries) {
			Trail.RemoveAt(0);
		}
		Trail.Add(new VmTrailItem {
			TimeText = MkTime(Ev.Ts),
			KindText = Ev.Type.ToString(),
			Summary = MkTrailSummary(Ev),
			Detail = Display.Truncate(
				Ev.Text ?? Ev.Result ?? Ev.ErrMsg ?? ""
				,MaxTrailDetailChars
				,out _
			),
		});
	}

	private static partial str MkTime(i64 UnixMs) {
		try {
			return DateTimeOffset.FromUnixTimeMilliseconds(UnixMs).ToLocalTime().ToString("HH:mm");
		} catch (ArgumentOutOfRangeException) {
			return "";
		}
	}

	private static partial str MkTrailSummary(SessEv Ev) {
		var T = Ev.Text ?? Ev.Result ?? Ev.ErrMsg ?? "";
		if (T.Length > 60) {
			T = T[..60] + "…";
		}
		return T.Replace("\n", " ");
	}
}
