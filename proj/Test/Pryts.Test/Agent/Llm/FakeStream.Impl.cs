//Impl: 聲明見 FakeStream.cs。
namespace Pryts.Test.Agent.Llm;

public partial class FakeStream{
	public override partial i32 Read(u8[] Buffer, i32 Offset, i32 Count){
		if(Block){
			throw new NotSupportedException("a blocking fake stream must be read asynchronously");
		}
		return ReadCore(Buffer.AsSpan(Offset, Count));
	}

	public override partial Task<i32> ReadAsync(u8[] Buffer, i32 Offset, i32 Count, CT Ct){
		return ReadAsync(Buffer.AsMemory(Offset, Count), Ct).AsTask();
	}

	public override partial ValueTask<i32> ReadAsync(Memory<u8> Buffer, CT Ct){
		// 1: 阻塞模式: 等一個永遠不會來的資料, 取消時由 Task.Delay 拋 OperationCanceledException。
		if(Block){
			return new ValueTask<i32>(BlockForever(Ct));
		}
		// 2: 一般模式: 同步複製即可, 讀取本身不做真正的 I/O。
		try{
			return new ValueTask<i32>(ReadCore(Buffer.Span));
		} catch(IOException Ex){
			return ValueTask.FromException<i32>(Ex);
		}
	}

	private partial i32 ReadCore(Span<u8> Buffer){
		// 到了中斷點就出事: 之前的位元組已經交給呼叫方, 之後的讀取才失敗。
		if(ThrowAt >= 0 && Pos >= ThrowAt){
			throw new IOException("simulated stream failure");
		}
		var Remain = Data.Length - Pos;
		if(Remain <= 0){
			return 0;
		}
		var Count = Math.Min(Buffer.Length, Remain);
		if(ThrowAt >= 0){
			Count = Math.Min(Count, ThrowAt - Pos);
		}
		Data.AsSpan(Pos, Count).CopyTo(Buffer);
		Pos += Count;
		return Count;
	}

	[Doc("永遠等待, 直到取消。")]
	private static partial async Task<i32> BlockForever(CT Ct){
		await Task.Delay(Timeout.Infinite, Ct).ConfigureAwait(false);
		return 0;
	}
}
