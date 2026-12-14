namespace Pryts.Biz.Agent.Tools;

using Pryts.Biz.Agent;
using Tsinswreng.CsCore;

[Doc("""
工具的串流 spill 檔。

*為何需要*：`SvcSpill.SpillAsync` 只能一次寫入完整字串；背景任務與大型 grep
不能先把所有輸出留在記憶體再落檔。本類直接開檔、逐行寫入、定期 flush。
*路徑*：沿用 `SvcSpill` 的 `sessions/{id}/spill/{ULID}.txt`。
""")]
public sealed partial class ToolSpillStream : IAsyncDisposable {
	[Doc("已配置的完整檔案路徑；開啟失敗時為空串。")]
	public str Path {get; private set;} = "";

	[Doc("目前的 StreamWriter；Finish／Dispose 後為 null。")]
	StreamWriter? Writer;

	[Doc("已寫入的字符數。")]
	i64 Chars;

	[Doc("已寫入的字符數；供 job_output 的提示使用。")]
	public i64 CharCount => Chars;

	[Doc("上次 flush 時的字符數。")]
	i64 LastFlushChars;

	[Doc("開啟一個新的 spill 檔；失敗時回 null 與可讀原因。")]
	public static partial ToolSpillStream? Open(SvcSpill Spill, str SessId, out str? Err);

	[Doc("追加一行並換行；緩衝滿 64 KiB 時 flush。")]
	public partial Task WriteLineAsync(str Line, CT Ct);

	[Doc("收尾；Keep 為 false 時刪掉這個檔案（例如任務沒有截斷）。")]
	public partial Task<SvcSpill.SpillResult> FinishAsync(bool Keep, CT Ct);

	[Doc("釋放 writer；未 Finish 時呼叫。")]
	public partial ValueTask DisposeAsync();
}
