namespace Pryts.Server.Headless;

using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
無界面模式的輸出：正文走標準輸出，其餘走標準錯誤。

*為何嚴格分開*: 助手正文可能被別的程式直接接管（管線、腳本、編輯器），
工具摘要與日誌混進去就毀了正文。故只有助手正文（或 `--json` 的事件行）能進標準輸出。

*`--json` 模式*: 每條持久事件序列化成一行 JSON；正文是其中的 AssistantMsg 事件，
不再另外輸出純文字，避免同一段內容出現兩次。
""")]
public partial class HeadlessOutput {
	[Doc("是否以 JSONL 輸出事件。")]
	public bool Json { get; set; }

	[Doc("標準輸出的寫入端；測試可換成 StringWriter。")]
	public TextWriter Out { get; set; } = Console.Out;

	[Doc("標準錯誤的寫入端；測試可換成 StringWriter。")]
	public TextWriter Err { get; set; } = Console.Error;

	[Doc("把一條事件寫到對應的通道。")]
	public partial void EmitEv(SessEv Ev);

	[Doc("把一條人類可讀的訊息寫到標準錯誤並立即沖出。")]
	public partial void EmitHuman(str Line);

	[Doc("寫一行錯誤；能給出具體建議時再補一行提示。")]
	public partial void EmitErr(str Message);

	[Doc($$"""
	針對常見失敗給一句可操作的提示。
	#Prm[{{nameof(Message)}}][原始錯誤訊息。]
	#Rtn[提示文字；沒有對應建議時為 null。]
	""")]
	public static partial str? MkHint(str Message);

	[Doc("事件 → 一行 JSON（供 `--json`）。")]
	public static partial str MkJsonLine(SessEv Ev);

	[Doc("工具調用 → 一行摘要。")]
	public static partial str MkToolCallLine(SessEv Ev);

	[Doc("工具結果 → 一行摘要；失敗要看得出來。")]
	public static partial str MkToolResultLine(SessEv Ev);

	[Doc("用量 → 一行摘要。")]
	public static partial str MkUsageLine(SessEv Ev);

	[Doc("壓縮事件 → 一行摘要。")]
	public static partial str MkCompactLine(SessEv Ev);

	[Doc("輪次結束 → 一行摘要。")]
	public static partial str MkTurnEndLine(SessEv Ev);

	[Doc("會話列表的一行：id、標題、更新時間。")]
	public static partial str MkListLine(SessMeta Meta);

	[Doc("把長文字壓成單行並截斷；工具輸出可能很長，命令行只看摘要。")]
	public static partial str Clip(str? Text, i32 Max);
}
