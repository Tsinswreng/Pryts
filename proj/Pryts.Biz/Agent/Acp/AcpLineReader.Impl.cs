namespace Pryts.Biz.Agent.Acp;

using System.Text;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpLineReader)}} 的實現。")]
public partial class AcpLineReader {
	public partial AcpLineReader(Stream In, i32 MaxLineBytes) {
		// 1: 兩件事都要能用, 否則讀取語義不成立, 寧可在建立期就炸。
		this.In = In ?? throw new ArgumentNullException(nameof(In));
		if (MaxLineBytes <= 0) {
			throw new ArgumentOutOfRangeException(nameof(MaxLineBytes), "MaxLineBytes must be positive.");
		}
		this.MaxLineBytes = MaxLineBytes;
		// 2: 初始緩衝取「一個讀塊」與上限的較小者; 之後按需要長。
		_Buf = new u8[Math.Min(ChunkBytes, MaxLineBytes)];
	}

	public partial async Task<AcpLine?> ReadAsync(CT Ct) {
		while (true) {
			// 1: 先看已經緩衝的資料裡有沒有換行——上一次 read 可能一次給了多行。
			if (_End > _Start) {
				var Span = _Buf.AsSpan(_Start, _End - _Start);
				var Idx = Span.IndexOf(Newline);
				if (Idx >= 0) {
					// 1.1: 丟棄模式下找到換行 => 這一行超長, 回標記讓上層報錯。
					if (_Discarding) {
						_Discarding = false;
						SkipThrough(Idx);
						return new AcpLine { TooLong = true };
					}
					// 1.2: 整行剛好都在緩衝裡, 但長度已超限: 一樣丟棄, 不回半條。
					if (Idx > MaxLineBytes) {
						SkipThrough(Idx);
						return new AcpLine { TooLong = true };
					}
					// 1.3: 正常情況: 解碼這一行(不含換行), 再把游標推過換行。
					var Text = Decode(Idx);
					SkipThrough(Idx);
					return new AcpLine { Text = Text };
				}
				// 1.4: 沒有換行: 已經超限就整批丟掉並進入丟棄模式; 否則繼續讀。
				if (_Discarding) {
					_Start = _End = 0;
				} else if (_End - _Start > MaxLineBytes) {
					_Discarding = true;
					_Start = _End = 0;
				}
			} else {
				// 2: 緩衝已空; 歸零游標, 免得以後每次都從大偏移起算。
				_Start = _End = 0;
			}

			// 3: 騰出可寫空間再讀。丟棄模式下不必再長緩衝, 只要一個讀塊就夠。
			EnsureSpace();

			// 4: 向底層要資料; 取消令牌直接傳進去, 行程要停時不會卡在 read 上。
			var N = await In.ReadAsync(_Buf.AsMemory(_End), Ct).ConfigureAwait(false);
			if (N == 0) {
				// 4.1: EOF。緩衝裡還有殘餘就當最後一行交出去(容忍末尾沒有換行);
				//      正在丟棄的超長行則直接作廢。
				if (!_Discarding && _End > _Start) {
					var Text = Decode(_End - _Start);
					_Start = _End = 0;
					return new AcpLine { Text = Text };
				}
				return null;
			}
			_End += N;
		}
	}

	[Doc("""
	把緩衝前段騰出空間: 先搬移殘餘, 不夠再增長; 增長量以「上限 + 一個讀塊」為界。

	#Throw[InvalidOperationException][上限已到卻仍無空間時; 那代表上限檢查有漏, 屬於本類的缺陷。]
	""")]
	void EnsureSpace() {
		// 1: 尾部還有空的就直接用。
		if (_End < _Buf.Length) {
			return;
		}
		// 2: 頭部有已讀走的部分就搬回起點, 這是最省的。
		if (_Start > 0) {
			var Remain = _End - _Start;
			Buffer.BlockCopy(_Buf, _Start, _Buf, 0, Remain);
			_Start = 0;
			_End = Remain;
			if (_End < _Buf.Length) {
				return;
			}
		}
		// 3: 真的不夠長就翻倍, 但不超過「上限 + 一個讀塊」——超過的部分必然會被丟棄。
		var Cap = MaxLineBytes + ChunkBytes;
		var NewLen = Math.Min(Math.Max(_Buf.Length * 2, ChunkBytes), Cap);
		if (NewLen <= _Buf.Length) {
			throw new InvalidOperationException(
				$"{nameof(AcpLineReader)} buffer cannot grow past {Cap} bytes; the line limit check is inconsistent."
			);
		}
		Array.Resize(ref _Buf, NewLen);
	}

	[Doc("""
	解碼當前行的前 Len 個位元組, 並去掉行尾的 CR。

	#Prm[Len][行長(不含換行), 位元組]
	#Rtn[解碼後的文字]
	""")]
	str Decode(i32 Len) {
		// 1: UTF-8 解碼; 一行之內的位元組一定是完整字元(換行不會出現在多位元組序列中間)。
		var Text = Encoding.UTF8.GetString(_Buf, _Start, Len);
		// 2: 容忍 CRLF 的行尾。
		return Text.EndsWith('\r') ? Text[..^1] : Text;
	}

	[Doc("""
	把游標推過長度為 Len 的內容與其後的換行。

	#Prm[Len][內容長度, 不含換行]
	""")]
	void SkipThrough(i32 Len) {
		_Start += Len + 1;
		// 1: 游標越過終點代表整批都用完了, 歸零以免後續計算出現負長度。
		if (_Start >= _End) {
			_Start = _End = 0;
		}
	}
}
