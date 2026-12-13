namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

[Doc("""
對話區的純文字處理工具。

*為何獨立成一個類*: 截斷規則在氣泡與工具卡片上都要用；寫在各自的屬性裡遲早出現
「一處算字元、一處算位元組」這種不一致。這裡只有純函數，故可單獨測。
""")]
public static partial class Display {
	[Doc($$"""
	把文字截到指定長度。
	#Prm[{{nameof(Text)}}][原文；null 視為空字串。]
	#Prm[{{nameof(Max)}}][最多保留幾個字元；小於等於 0 時回空字串。]
	#Prm[{{nameof(Truncated)}}][輸出：是否真的截掉了內容。]
	#Rtn[截斷後的文字。]
	""")]
	public static partial str Truncate(str? Text, i32 Max, out bool Truncated);
}
