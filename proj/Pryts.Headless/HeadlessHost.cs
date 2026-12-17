namespace Pryts.Server.Headless;

using Tsinswreng.CsCore;

[Doc("""
無界面模式的入口：解析參數、裝配本地客戶端、跑完就返回退出碼。

*不建 WebApplication、不走 ACP*: 這條路徑只用到引擎與會話存儲；
HTTP 服務、資料庫、協議宿主都不參與。
*日誌一律 stderr*: 標準輸出只留正文或 `--json` 的事件行。
""")]
public static partial class HeadlessHost {
	[Doc($$"""
	這串參數是不是無界面模式（帶 `--run`、`--list` 或 `--delete`）。
	*為何不呼叫 {{nameof(HeadlessArgs.TryParse)}}*: 這裡只做分流，參數錯要留給
	{{nameof(Run)}} 去印用法與回退出碼 2。
	""")]
	public static partial bool IsHeadless(IList<str> Args);

	[Doc($$"""
	執行無界面模式。
	#Prm[{{nameof(Args)}}][命令列參數（不含程式名）。]
	#Rtn[退出碼；0 成功、1 失敗、2 參數錯。]
	""")]
	public static partial Task<i32> Run(IList<str> Args, CT Ct);
}
