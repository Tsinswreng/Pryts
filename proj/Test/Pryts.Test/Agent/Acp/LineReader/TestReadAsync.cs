namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片只測 `{{nameof(AcpLineReader.ReadAsync)}}`。")]
public partial class TestAcpLineReader {
	[Doc("掛上用例。")]
	public partial void RegisterReadAsync();

	[Doc("資料一個位元組一個位元組到達時仍能拼出整行。")]
	public partial Task<obj?> ReadAsync_ChunkedArrival(obj? O);

	[Doc("一次讀到多行時逐行交出。")]
	public partial Task<obj?> ReadAsync_MultipleLinesInOneChunk(obj? O);

	[Doc("UTF-8 的多位元組字元被切成兩段時不會變成亂碼。")]
	public partial Task<obj?> ReadAsync_MultibyteSplitAcrossChunks(obj? O);

	[Doc("CRLF 行尾不會把 CR 留在內容裡。")]
	public partial Task<obj?> ReadAsync_CrLf(obj? O);

	[Doc("上限內的大行完整讀出(例如一張圖的 Base64)。")]
	public partial Task<obj?> ReadAsync_LongLineWithinLimit(obj? O);

	[Doc("超長行被丟棄並標記, 下一行照常讀得到。")]
	public partial Task<obj?> ReadAsync_TooLongThenNextLine(obj? O);

	[Doc("EOF 前沒有換行的殘餘也要交出去。")]
	public partial Task<obj?> ReadAsync_EofWithoutNewline(obj? O);

	[Doc("取消令牌能叫醒阻塞中的讀取。")]
	public partial Task<obj?> ReadAsync_Cancelled(obj? O);

	[Doc("空流直接回 EOF。")]
	public partial Task<obj?> ReadAsync_EmptyStream(obj? O);
}
