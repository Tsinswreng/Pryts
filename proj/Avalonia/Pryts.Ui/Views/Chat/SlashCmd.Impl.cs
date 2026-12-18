namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

// 實現文件：只放 SlashCmd 的實現，聲明見 SlashCmd.cs。

public partial class SlashCmd {

	public static partial SlashCmd Parse(str? Text) {
		var R = new SlashCmd { Raw = Text ?? "" };
		var Body = R.Raw.Trim();

		// 1: 不是以斜線開頭就不是命令；前後空白不算命令的一部分。
		if (!Body.StartsWith('/')) {
			R.Kind = ESlashCmdKind.None;
			return R;
		}

		// 2: 只有一個斜線也當成「未知命令」，讓使用者看到可用清單。
		var Tail = Body[1..].Trim();
		if (Tail.Length == 0) {
			R.Kind = ESlashCmdKind.Unknown;
			return R;
		}

		// 3: 命令名到第一個空白為止；其餘整段是參數（參數裡可以有空白，例如模型名不會有，但保留彈性）。
		var Space = Tail.IndexOfAny([' ', '\t']);
		var Name = Space < 0 ? Tail : Tail[..Space];
		R.Name = Name.ToLowerInvariant();
		R.Arg = Space < 0 ? "" : Tail[(Space + 1)..].Trim();

		R.Kind = R.Name switch {
			"clear" => ESlashCmdKind.Clear,
			"compact" => ESlashCmdKind.Compact,
			"model" => ESlashCmdKind.Model,
			"perm" => ESlashCmdKind.Perm,
			"cwd" => ESlashCmdKind.Cwd,
			_ => ESlashCmdKind.Unknown,
		};
		return R;
	}

	public static partial str Usage() {
		return """
可用命令：
/clear                開一個新會話（同一工作目錄）；舊會話仍保留在清單裡
/compact              立即壓縮上下文
/model [名稱]         顯示目前模型，或切換本會話的模型
/perm [full|readonly] 顯示目前權限，或切換權限模式
/cwd [路徑]           顯示目前工作目錄，或切換本會話的工作目錄
""";
	}
}
