namespace Pryts.Test.Agent.Acp.Fakes;

using System.Threading.Channels;
using Tsinswreng.CsCore;

[Doc("""
記憶體中的推入式流: 一端寫、另一端讀, 讀不到就等。

*為何不用 `MemoryStream`*: 伺服器的讀取迴圈把「讀到 0」當成 EOF;
`MemoryStream` 一旦讀到底就永遠回 0, 測試就沒辦法「先送第一條請求、
等回應、再送第二條」。本類讓寫入端在讀取端等待時才供資料, 只有明確
{{nameof(CompleteWriting)}} 之後讀取端才會看到 EOF。
*用途*: 端到端測試用它代替 stdin／stdout, 不必碰真實進程。
*為何不拆 Decl/Impl*: 它是 `Stream` 的測試替身, 所有成員都是框架要求的覆寫,
拆開只會讓「哪個覆寫在哪」更難找。
""")]
public class ChannelStream : Stream {
	[Doc("寫入端推入的資料塊; 讀取端按順序取。")]
	readonly Channel<u8[]> _Chan = Channel.CreateUnbounded<u8[]>(new UnboundedChannelOptions {
		SingleReader = true,
		SingleWriter = false,
	});

	[Doc("當前正在消費的資料塊; null 表示手上沒有殘餘。")]
	u8[]? _Cur;

	[Doc("當前資料塊已消費到的位置。")]
	i32 _CurPos;

	[Doc("建一個空流; 兩端都可讀可寫。")]
	public ChannelStream() {
		// 1: 沒有東西要初始化; 資料塊在第一次寫入時才進來。
	}

	[Doc("""
	標記寫入結束: 之後讀取端讀完手上的資料就會看到 EOF。

	*為何不放在 Dispose*: 測試常需要在「關閉輸入」之後仍繼續讀輸出,
	把 EOF 與釋放綁在一起會逼測試提前丟掉流。
	""")]
	public void CompleteWriting() {
		// 1: 讓讀取端在吃完手上的資料後看到 EOF。
		_Chan.Writer.TryComplete();
	}

	public override bool CanSeek => false;
	public override bool CanRead => true;
	public override bool CanWrite => true;
	public override long Length => throw new NotSupportedException();

	public override long Position {
		get => throw new NotSupportedException();
		set => throw new NotSupportedException();
	}

	public override async ValueTask<i32> ReadAsync(Memory<u8> Buffer, CT Ct = default) {
		while (true) {
			// 1: 手上還有當前塊的殘餘就直接交出去。
			if (_Cur is not null && _CurPos < _Cur.Length) {
				var N = Math.Min(Buffer.Length, _Cur.Length - _CurPos);
				_Cur.AsSpan(_CurPos, N).CopyTo(Buffer.Span);
				_CurPos += N;
				return N;
			}

			// 2: 沒有殘餘就等下一塊; 寫入端已結束時 WaitToReadAsync 回 false。
			if (!await _Chan.Reader.WaitToReadAsync(Ct).ConfigureAwait(false)) {
				return 0;
			}
			// 3: 取一塊; 取不到代表別的讀者搶走了(本類約定單讀者, 故只是保險)。
			if (_Chan.Reader.TryRead(out var Next)) {
				_Cur = Next;
				_CurPos = 0;
			}
		}
	}

	public override i32 Read(u8[] Buffer, i32 Offset, i32 Count) {
		// 1: 框架可能走同步路徑; 直接等異步版本, 測試裡不會因此死鎖。
		return ReadAsync(Buffer.AsMemory(Offset, Count)).AsTask().GetAwaiter().GetResult();
	}

	public override Task<i32> ReadAsync(u8[] Buffer, i32 Offset, i32 Count, CT Ct) {
		// 1: 舊式重載轉給 Memory 版, 兩條路徑行為一致。
		return ReadAsync(Buffer.AsMemory(Offset, Count), Ct).AsTask();
	}

	public override ValueTask WriteAsync(ReadOnlyMemory<u8> Buffer, CT Ct = default) {
		// 1: 推入一份副本; 呼叫方之後改動自己的緩衝不會影響已寫入的內容。
		_Chan.Writer.TryWrite(Buffer.ToArray());
		return default;
	}

	public override void Write(u8[] Buffer, i32 Offset, i32 Count) {
		// 1: 同步寫入; 同樣只複製需要的區段。
		_Chan.Writer.TryWrite(Buffer.AsSpan(Offset, Count).ToArray());
	}

	public override Task WriteAsync(u8[] Buffer, i32 Offset, i32 Count, CT Ct) {
		// 1: 轉給同步版本; 本流沒有背壓, 不需要真的異步。
		Write(Buffer, Offset, Count);
		return Task.CompletedTask;
	}

	public override void Flush() {
		// 1: 無緩衝, 沒有事要做。
	}

	public override long Seek(long Offset, SeekOrigin Origin) => throw new NotSupportedException();

	public override void SetLength(long Value) => throw new NotSupportedException();
}
