namespace Pryts.Test.Agent.Llm;

using Tsinswreng.CsCore;

[Doc("""
假的響應內容流: 在指定位置拋 `IOException`, 或一直阻塞到被取消。

*為何需要它*: 串流中斷與超時的分類發生在「讀響應體」這一層, 只有讓讀取本身出事才測得到;
用 `StringContent` 回放的串流永遠是完整的, 測不出這兩條路徑。
""")]
public partial class FakeStream : Stream{
	[Doc("要回放的位元組; 中斷時只回放到 `ThrowAt` 為止。")]
	public u8[] Data {get;set;} = [];

	[Doc("讀到這個位元組數之後拋 `IOException`; 負數表示永不拋。")]
	public i32 ThrowAt {get;set;} = -1;

	[Doc("為真時一讀就永遠等, 直到取消; 用來模擬卡住的連線。")]
	public bool Block {get;set;}

	[Doc("當前讀到的位置。")]
	public i32 Pos {get;set;}

	public override bool CanRead => true;
	public override bool CanSeek => false;
	public override bool CanWrite => false;
	public override i64 Length => Data.Length;

	public override i64 Position{
		get => Pos;
		set => throw new NotSupportedException();
	}

	public override void Flush(){
	}

	[Doc("同步讀; 阻塞模式不支援走這條路(測試一律用異步)。")]
	public override partial i32 Read(u8[] Buffer, i32 Offset, i32 Count);

	[Doc("異步讀的陣列版; 轉發到記憶體版。")]
	public override partial Task<i32> ReadAsync(u8[] Buffer, i32 Offset, i32 Count, CT Ct);

	[Doc("異步讀; 阻塞與中途拋錯都在這裡。")]
	public override partial ValueTask<i32> ReadAsync(Memory<u8> Buffer, CT Ct = default);

	public override i64 Seek(i64 Offset, SeekOrigin Origin){
		throw new NotSupportedException();
	}

	public override void SetLength(i64 Value){
		throw new NotSupportedException();
	}

	public override void Write(u8[] Buffer, i32 Offset, i32 Count){
		throw new NotSupportedException();
	}

	[Doc("把資料複製進緩衝; 到 `ThrowAt` 就拋錯。")]
	private partial i32 ReadCore(Span<u8> Buffer);

	[Doc("永遠等待, 直到取消。")]
	private static partial Task<i32> BlockForever(CT Ct);
}
