namespace Pryts.Biz.Agent.Tools;

using Tsinswreng.CsCore;

[Doc("""
最小 shell 詞法切分器。

*用途*：命令閘門要先看「第一個詞是不是 git、後面有沒有 -C」，
不能只用一條正則掃整串；這裡只做切詞，不執行 shell、不展開變數。
*支援*：單引號、雙引號、反斜線轉義、空白分隔；`|`、`;`、`>`、`<`
切成獨立 token，讓呼叫方能辨識管道與重定向。
""")]
public static partial class ShellTokens {
	[Doc("把命令切成 token；不合法引號不會拋，會把剩餘字串當普通文字收尾。")]
	public static partial IList<str> Split(str Command);
}
