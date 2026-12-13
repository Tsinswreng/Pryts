namespace Pryts.Ui.Views.Chat;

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
}
