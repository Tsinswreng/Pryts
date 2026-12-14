namespace Pryts.Biz.Agent.Tools;

using System.Text;

// 實現文件：只放 BashOutput 的函數實現，聲明見 BashOutput.cs。
public static partial class BashOutput {
	public static partial str Decode(ReadOnlySpan<byte> Bytes) {
		str Text;
		try {
			Text = StrictUtf8.GetString(Bytes);
		} catch (DecoderFallbackException) {
			// 非合法 UTF-8：中文 Windows 的原生工具常吐 GBK；解一次再回。
			_ = CodePagesReady.Value;
			try {
				Text = Encoding.GetEncoding(936).GetString(Bytes);
			} catch (ArgumentException) {
				// 連 GBK 都不可用時，只能保留一個可讀的替代；不要拋出工具邊界。
				Text = Encoding.UTF8.GetString(Bytes);
			}
		}

		if (Text.Length > 0 && Text[0] == '\uFEFF') {
			Text = Text[1..];
		}
		return Text.TrimEnd('\r');
	}

	public static partial async Task PumpAsync(Stream Stream, Action<str> OnLine, CT Ct) {
		var Buffer = new byte[8192];
		using var Pending = new MemoryStream();
		var Truncated = false;

		while (true) {
			var N = await Stream.ReadAsync(Buffer.AsMemory(), Ct);
			if (N == 0) {
				break;
			}
			for (var i = 0; i < N; i++) {
				var B = Buffer[i];
				if (B == (byte)'\n') {
					Emit(Pending, ref Truncated, OnLine);
				} else if (Pending.Length < MaxLineBytes) {
					Pending.WriteByte(B);
				} else {
					// 行過長：只記標記，不再把剩餘位元組留在記憶體。
					Truncated = true;
				}
			}
		}

		if (Pending.Length > 0 || Truncated) {
			Emit(Pending, ref Truncated, OnLine);
		}
	}

	static void Emit(MemoryStream Pending, ref bool Truncated, Action<str> OnLine) {
		var Line = Decode(Pending.ToArray());
		if (Truncated) {
			Line += $" [line truncated at {MaxLineBytes} bytes]";
		}
		Pending.SetLength(0);
		Truncated = false;
		OnLine(Line);
	}
}
