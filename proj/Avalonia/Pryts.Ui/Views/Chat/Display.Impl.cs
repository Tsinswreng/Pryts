namespace Pryts.Ui.Views.Chat;

using System.Text;
using Tsinswreng.CsCore;

// 實現文件：只放 Display.Truncate 的實現，聲明見 Display.cs。

public static partial class Display {

	public static partial str Truncate(str? Text, i32 Max, out bool Truncated) {
		Text ??= "";
		// 邊界：上限非正數時沒有可保留的內容，但仍然要正確回報「有東西被截掉」。
		if (Max <= 0) {
			Truncated = Text.Length > 0;
			return "";
		}
		if (Text.Length <= Max) {
			Truncated = false;
			return Text;
		}
		Truncated = true;
		// 用字元切而不是位元組：中文字被切成半個會變成亂碼，字元邊界對顯示也安全。
		return Text[..Max];
	}

	public static partial str BreakLongRuns(str? Text, i32 MaxRun = 24) {
		Text ??= "";
		if (MaxRun <= 0 || Text.Length <= MaxRun) {
			return Text;
		}
		// 1: 先快速判斷有沒有需要處理的長串；多數訊息都有空白，不必逐字重建。
		var Run = 0;
		var Need = false;
		foreach (var R in Text.EnumerateRunes()) {
			if (Rune.IsWhiteSpace(R)) {
				Run = 0;
			}
			else if (++Run > MaxRun) {
				Need = true;
				break;
			}
		}
		if (!Need) {
			return Text;
		}

		// 2: 逐個 Rune 重建；以 Rune 為單位才不會把代理對切成兩半。
		var Sb = new System.Text.StringBuilder(Text.Length + Text.Length / MaxRun + 4);
		Run = 0;
		foreach (var R in Text.EnumerateRunes()) {
			if (Rune.IsWhiteSpace(R)) {
				Run = 0;
				Sb.Append(R.ToString());
				continue;
			}
			if (Run == MaxRun) {
				// 零寬空格：只給排版一個斷點，本身不佔寬度。
				Sb.Append('\u200B');
				Run = 0;
			}
			Sb.Append(R.ToString());
			Run++;
		}
		return Sb.ToString();
	}
}
