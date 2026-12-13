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

	[Doc($$"""
	在過長的「無空白字串」裡插入零寬空格，讓文字方塊能斷行。
	*為何需要*: Avalonia 的 `Wrap` 只在空白與 CJK 邊界斷行；一整段無空白的 token
	（例如貼上的 base64 或整段亂碼）會撐出氣泡並被裁掉。插入 U+200B 只是給排版一個斷點，
	字元本身不可見，複製出去仍是原文（複製會帶到零寬字元，但顯示與換行才正確）。
	#Prm[{{nameof(Text)}}][原文；null 視為空字串。]
	#Prm[{{nameof(MaxRun)}}][每段最多幾個字元就插一個斷點；小於等於 0 時不處理。]
	#Rtn[插入斷點後的文字。]
	""")]
	public static partial str BreakLongRuns(str? Text, i32 MaxRun = 24);
}
