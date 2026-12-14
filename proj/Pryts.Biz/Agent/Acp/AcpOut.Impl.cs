namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("{{nameof(AcpOut)}} 的實現。")]
public partial class AcpOut {
	public partial AcpOut(Stream Out) {
		// 1: 流必須存在; 沒有流就沒有協議, 寧可在建立期就炸。
		this.Out = Out ?? throw new ArgumentNullException(nameof(Out));
	}

	public partial void Close() {
		// 1: 只是一個旗標; 寫入鎖仍由正在寫的那一條持有, 它會自己收尾。
		IsBroken = true;
	}

	public partial async Task SendLine(str Line, CT Ct) {
		// 1: 已斷線或已取消就別再碰流; 讓呼叫方不必層層判斷。
		if (IsBroken || Ct.IsCancellationRequested) {
			return;
		}
		// 2: 先編碼成位元組再搶鎖, 縮短持鎖時間。
		var Body = System.Text.Encoding.UTF8.GetBytes(Line);

		await _Lock.WaitAsync(Ct).ConfigureAwait(false);
		try {
			// 3: 一條訊息 = 內容 + LF; 兩次寫入都在鎖內, 不會與別條交錯。
			await Out.WriteAsync(Body, Ct).ConfigureAwait(false);
			await Out.WriteAsync(NewLine, Ct).ConfigureAwait(false);
			// 4: 協議要即時, 不能等緩衝滿; stdout 被重導向時尤其如此。
			await Out.FlushAsync(Ct).ConfigureAwait(false);
		} catch (Exception Ex) when (Ex is IOException or ObjectDisposedException or NotSupportedException) {
			// 5: 客戶端走了或流已關; 記下狀態, 之後的寫入直接跳過。
			IsBroken = true;
		} catch (OperationCanceledException) {
			// 6: 連線正在關閉, 寫到一半被取消不是錯誤: 這條訊息本來就送不到了。
			//    吞掉才不會把取消當成引擎的失敗往上拋。
			IsBroken = true;
		} finally {
			_Lock.Release();
		}
	}

	public partial async Task SendNotification(str Method, str ParamsJson, CT Ct) {
		// 1: 通知的成形完全交給編解碼層, 本類只管送。
		var Line = AcpCodec.MkNotification(Method, ParamsJson);
		await SendLine(Line, Ct).ConfigureAwait(false);
	}
}
