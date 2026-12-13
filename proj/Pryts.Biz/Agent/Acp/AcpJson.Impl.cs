namespace Pryts.Biz.Agent.Acp;

using System.Buffers;
using System.Text;
using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpJson)}} 的實現。")]
public static partial class AcpJson {
	public static partial str Write(Action<Utf8JsonWriter> Fn) {
		// 1: 先寫進 UTF-8 緩衝; 用 Utf8JsonWriter 是為了讓轉義、數字格式都由一個地方決定。
		var Buf = new ArrayBufferWriter<u8>(initialCapacity: 512);
		using (var W = new Utf8JsonWriter(Buf, WriterOpt)) {
			Fn(W);
		}
		// 2: 只在最後解一次字串; 寫入器本身不接受字串輸出。
		return Encoding.UTF8.GetString(Buf.WrittenSpan);
	}

	public static partial void WriteRaw(Utf8JsonWriter Writer, str Json) {
		// 1: 原文已經是合法 JSON, 不驗證也不重新轉義。
		Writer.WriteRawValue(Json, skipInputValidation: true);
	}

	public static partial bool IsValid(str Json) {
		// 1: 空字串不是「合法 JSON」, 但也不該當成錯誤輸入處理, 直接回 false。
		if (string.IsNullOrWhiteSpace(Json)) {
			return false;
		}
		try {
			// 2: 解完立刻丟; 這裡只關心合法性, 不關心內容。
			using var Doc = JsonDocument.Parse(Json);
			return true;
		} catch (JsonException) {
			return false;
		}
	}
}
