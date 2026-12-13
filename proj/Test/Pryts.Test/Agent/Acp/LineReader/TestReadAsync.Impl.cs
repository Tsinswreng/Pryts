namespace Pryts.Test.Agent.Acp;

using System.Text;
using Pryts.Biz.Agent.Acp;
using Pryts.Test.Agent.Acp.Fakes;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpLineReader)}} 的 `ReadAsync` 分片實現。")]
public partial class TestAcpLineReader {
	public partial void RegisterReadAsync() {
		this.AddTestCase(nameof(ReadAsync_ChunkedArrival), ReadAsync_ChunkedArrival!);
		this.AddTestCase(nameof(ReadAsync_MultipleLinesInOneChunk), ReadAsync_MultipleLinesInOneChunk!);
		this.AddTestCase(nameof(ReadAsync_MultibyteSplitAcrossChunks), ReadAsync_MultibyteSplitAcrossChunks!);
		this.AddTestCase(nameof(ReadAsync_CrLf), ReadAsync_CrLf!);
		this.AddTestCase(nameof(ReadAsync_LongLineWithinLimit), ReadAsync_LongLineWithinLimit!);
		this.AddTestCase(nameof(ReadAsync_TooLongThenNextLine), ReadAsync_TooLongThenNextLine!);
		this.AddTestCase(nameof(ReadAsync_EofWithoutNewline), ReadAsync_EofWithoutNewline!);
		this.AddTestCase(nameof(ReadAsync_Cancelled), ReadAsync_Cancelled!);
		this.AddTestCase(nameof(ReadAsync_EmptyStream), ReadAsync_EmptyStream!);
	}

	public partial async Task<obj?> ReadAsync_ChunkedArrival(obj? O) {
		var T = Assert.IsTrue;
		// 1: 一個位元組一次地推進去, 模擬 stdin 分批到達。
		var Stream = new ChannelStream();
		foreach (var B in Encoding.UTF8.GetBytes("""{"a":1}""" + "\n")) {
			Stream.Write([B], 0, 1);
		}
		Stream.CompleteWriting();

		// 2: 讀取器必須把它拼成一整行, 之後才是 EOF。
		var Reader = new AcpLineReader(Stream, 1024);
		var Line = await Reader.ReadAsync(default);
		T(Line is not null && Line.Text == """{"a":1}""", $"expected the reassembled line, got {Line?.Text}");
		T(await Reader.ReadAsync(default) is null, "the stream ends after the only line");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_MultipleLinesInOneChunk(obj? O) {
		var T = Assert.IsTrue;
		// 1: 一次 read 給兩行: 讀取器必須逐行交出, 且第二次不再向底層要資料。
		var Stream = new ChannelStream();
		var Bytes = Encoding.UTF8.GetBytes("l1\nl2\n");
		Stream.Write(Bytes, 0, Bytes.Length);
		Stream.CompleteWriting();

		var Reader = new AcpLineReader(Stream, 1024);
		T((await Reader.ReadAsync(default))?.Text == "l1", "the first line comes first");
		T((await Reader.ReadAsync(default))?.Text == "l2", "the second line was buffered, not lost");
		T(await Reader.ReadAsync(default) is null, "then EOF");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_MultibyteSplitAcrossChunks(obj? O) {
		var T = Assert.IsTrue;
		// 1: 「中」的 UTF-8 是三個位元組; 故意在第二個位元組後切開。
		var Bytes = Encoding.UTF8.GetBytes("中\n");
		var Stream = new ChannelStream();
		Stream.Write(Bytes, 0, 2);
		Stream.Write(Bytes, 2, Bytes.Length - 2);
		Stream.CompleteWriting();

		var Line = await new AcpLineReader(Stream, 64).ReadAsync(default);
		T(Line?.Text == "中", $"a split multibyte character must survive, got {Line?.Text}");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_CrLf(obj? O) {
		var T = Assert.IsTrue;
		// 1: Windows 客戶端可能送 CRLF; 內容裡不該留下 CR。
		var Stream = new ChannelStream();
		var Bytes = Encoding.UTF8.GetBytes("x\r\n");
		Stream.Write(Bytes, 0, Bytes.Length);
		Stream.CompleteWriting();

		var Line = await new AcpLineReader(Stream, 1024).ReadAsync(default);
		T(Line?.Text == "x", $"expected \"x\", got {Line?.Text}");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_LongLineWithinLimit(obj? O) {
		var T = Assert.IsTrue;
		// 1: 一份 100 KB 的單行(例如圖片的 Base64)在上限內, 必須完整讀出。
		var Payload = new str('a', 100_000);
		var Stream = new ChannelStream();
		var Bytes = Encoding.UTF8.GetBytes(Payload + "\n");
		Stream.Write(Bytes, 0, Bytes.Length);
		Stream.CompleteWriting();

		var Line = await new AcpLineReader(Stream, 200_000).ReadAsync(default);
		T(Line is not null && !Line.TooLong, "a line under the limit is not discarded");
		T(Line!.Text?.Length == Payload.Length, $"expected {Payload.Length} characters, got {Line.Text?.Length}");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_TooLongThenNextLine(obj? O) {
		var T = Assert.IsTrue;
		// 1: 上限設 10; 第一行 16 個字元必須被丟棄並標記, 第二行照常讀得到。
		var Stream = new ChannelStream();
		var Bytes = Encoding.UTF8.GetBytes("0123456789ABCDEF\nok\n");
		Stream.Write(Bytes, 0, Bytes.Length);
		Stream.CompleteWriting();

		var Reader = new AcpLineReader(Stream, 10);
		var First = await Reader.ReadAsync(default);
		T(First is not null && First.TooLong, "the oversized line is flagged, not returned");
		var Second = await Reader.ReadAsync(default);
		T(Second?.Text == "ok", $"the following line must survive, got {Second?.Text}");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_EofWithoutNewline(obj? O) {
		var T = Assert.IsTrue;
		// 1: 有的客戶端最後一條訊息不補換行; 不能因此在 EOF 時把它吞掉。
		var Stream = new ChannelStream();
		var Bytes = Encoding.UTF8.GetBytes("tail");
		Stream.Write(Bytes, 0, Bytes.Length);
		Stream.CompleteWriting();

		var Reader = new AcpLineReader(Stream, 1024);
		T((await Reader.ReadAsync(default))?.Text == "tail", "the trailing bytes are returned");
		T(await Reader.ReadAsync(default) is null, "the next read reports EOF");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_Cancelled(obj? O) {
		var T = Assert.IsTrue;
		// 1: 沒有資料時讀取會一直等; 取消令牌必須能把它叫醒, 而不是卡住整個行程。
		var Stream = new ChannelStream();
		var Reader = new AcpLineReader(Stream, 1024);
		using var Cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

		var Cancelled = false;
		try {
			await Reader.ReadAsync(Cts.Token);
		} catch (OperationCanceledException) {
			Cancelled = true;
		}
		T(Cancelled, "cancelling the token must interrupt the blocked read");
		return NIL;
	}

	public partial async Task<obj?> ReadAsync_EmptyStream(obj? O) {
		var T = Assert.IsTrue;
		// 1: 一開啟就結束的流(客戶端立刻斷線)必須回 null, 不能拋。
		var Stream = new ChannelStream();
		Stream.CompleteWriting();
		T(await new AcpLineReader(Stream, 64).ReadAsync(default) is null, "an empty stream is EOF");
		return NIL;
	}
}
