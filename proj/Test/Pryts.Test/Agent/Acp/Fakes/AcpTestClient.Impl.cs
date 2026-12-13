namespace Pryts.Test.Agent.Acp.Fakes;

using System.Text;
using System.Text.Json;
using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpTestClient)}} 的實現。")]
public partial class AcpTestClient {
	public partial AcpTestClient() {
		// 1: 兩個方向的流都由屬性初始化器建立, 這裡沒有額外狀態。
	}

	public partial Task Send(str Json, CT Ct) {
		// 1: 寫入時補一個換行: 協議以 LF 分訊, 少這一個位元組伺服器就會一直等下去。
		var Bytes = Encoding.UTF8.GetBytes(Json + "\n");
		return In.WriteAsync(Bytes, 0, Bytes.Length, Ct);
	}

	public partial async Task<str?> ReadLine(CT Ct) {
		// 1: 累積位元組而不是字元: UTF-8 的一個字可能被切成多段,
		//    逐位元組轉字元會把中文變成亂碼。
		var Bytes = new List<u8>();
		while (true) {
			var N = await Out.ReadAsync(_ReadBuf.AsMemory(0, 1), Ct).ConfigureAwait(false);
			if (N == 0) {
				// 2: EOF。殘餘若有(伺服器每條都會補換行, 正常不會)也照樣交出。
				return Bytes.Count > 0 ? Decode(Bytes) : null;
			}
			if (_ReadBuf[0] == (u8)'\n') {
				return Decode(Bytes);
			}
			Bytes.Add(_ReadBuf[0]);
		}
	}

	[Doc("""
	把累積的位元組解成一行文字, 並去掉可能的行尾 CR。

	#Prm[Bytes][一行的位元組]
	#Rtn[文字]
	""")]
	static str Decode(IList<u8> Bytes) {
		// 1: 一次解碼才不會把多位元組字元拆壞。
		var Text = Encoding.UTF8.GetString([.. Bytes]);
		// 2: 容忍 CRLF。
		return Text.EndsWith('\r') ? Text[..^1] : Text;
	}

	public partial async Task<str> ReadUntilId(str Id, IList<str> Seen, CT Ct) {
		while (true) {
			// 1: 讀一行; 流結尾卻還沒看到回應, 代表伺服器沒有回應——直接讓測試失敗。
			var Line = await ReadLine(Ct).ConfigureAwait(false)
				?? throw new InvalidOperationException($"The server closed the stream before answering id {Id}.");

			// 2: 沒有 id 的就是通知(或空行), 收進 Seen 繼續找。
			using var Doc = JsonDocument.Parse(Line);
			var Root = Doc.RootElement;
			if (Root.TryGetProperty(AcpWire.Id, out var IdEl) && IdEl.GetRawText() == Id) {
				return Line;
			}
			Seen.Add(Line);
		}
	}

	public partial void CloseInput() {
		// 1: 標記 EOF; 伺服器讀完手上的資料後就會結束迴圈。
		In.CompleteWriting();
	}

	public static partial str MkRequest(i64 Id, str Method, str ParamsJson) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.Jsonrpc, AcpWire.JsonrpcVersion);
			W.WriteNumber(AcpWire.Id, Id);
			W.WriteString(AcpWire.Method, Method);
			W.WritePropertyName(AcpWire.Params);
			AcpJson.WriteRaw(W, ParamsJson);
			W.WriteEndObject();
		});
	}

	public static partial str MkNotification(str Method, str ParamsJson) {
		return AcpCodec.MkNotification(Method, ParamsJson);
	}

	public static partial str MkSessParams(str SessId) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.SessionId, SessId);
			W.WriteEndObject();
		});
	}
}
