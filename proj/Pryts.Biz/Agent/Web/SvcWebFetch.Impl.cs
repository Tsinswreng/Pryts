//Impl: 聲明見 SvcWebFetch.cs。
namespace Pryts.Biz.Agent.Web;

using System.Net;
using System.Text;

public partial class SvcWebFetch{
	[Doc("請求帶的 Accept; 明確說出只收文字, 讓伺服器不必回二進位。")]
	private const str AcceptHeader = "text/*, application/xhtml+xml, application/json, application/xml, */*;q=0.5";

	public partial SvcWebFetch(){
		// 自動重定向關掉: 最終位址與跳數由本類掌握。
		Http = new HttpClient(new SocketsHttpHandler{
			AllowAutoRedirect = false,
			AutomaticDecompression = DecompressionMethods.None,
		}){
			// 逾時由每次請求的 CancellationToken 管, 這裡不設總時長(串流可能很長)。
			Timeout = Timeout.InfiniteTimeSpan,
		};
	}

	public partial SvcWebFetch(HttpMessageHandler Handler){
		Http = new HttpClient(Handler){
			Timeout = Timeout.InfiniteTimeSpan,
		};
	}

	public partial async Task<WebFetchResult> FetchAsync(str Url, CT Ct){
		// 1: 只接受絕對的 http／https; 其他協議(file、ftp)一律拒絕, 免得變成讀本地檔案。
		if(!Uri.TryCreate(Url, UriKind.Absolute, out var Cur)
			|| (Cur.Scheme != Uri.UriSchemeHttp && Cur.Scheme != Uri.UriSchemeHttps)
		){
			return MkErr(EWebErr.InvalidUrl, $"Invalid URL `{Url}`: only absolute http/https URLs are supported.");
		}

		// 2: 整個請求(含讀完正文)共用一個逾時源。
		using var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		Cts.CancelAfter(Opt.Timeout);

		var Redirects = 0;
		while(true){
			HttpResponseMessage Resp;
			try{
				using var Req = new HttpRequestMessage(HttpMethod.Get, Cur);
				Req.Headers.UserAgent.ParseAdd(Opt.UserAgent);
				Req.Headers.Accept.ParseAdd(AcceptHeader);
				Resp = await Http
					.SendAsync(Req, HttpCompletionOption.ResponseHeadersRead, Cts.Token)
					.ConfigureAwait(false);
			}
			// 呼叫方取消與逾時都會表現為 OperationCanceledException, 靠外層 CT 區分。
			catch(OperationCanceledException) when(Ct.IsCancellationRequested){
				throw;
			} catch(OperationCanceledException){
				return MkErr(EWebErr.Timeout, $"Request to {Cur} timed out after {Opt.Timeout}.");
			} catch(HttpRequestException Ex){
				return MkErr(ClassifyNet(Ex), $"Failed to request {Cur}: {Ex.Message}");
			}

			using(Resp){
				var Status = (i32)Resp.StatusCode;

				// 3: 重定向: 自己跟, 並限制跳數, 避免無窮迴圈。
				if(Status is 301 or 302 or 303 or 307 or 308){
					var Loc = Resp.Headers.Location;
					if(Loc is null){
						return MkErr(EWebErr.Protocol, $"{Status} redirect from {Cur} has no Location header.");
					}
					Redirects++;
					if(Redirects > Opt.MaxRedirects){
						return MkErr(EWebErr.Protocol, $"Too many redirects (more than {Opt.MaxRedirects}) starting from {Url}.");
					}
					Cur = Loc.IsAbsoluteUri ? Loc : new Uri(Cur, Loc);
					continue;
				}

				// 4: 非 2xx 一律算失敗; 錯誤頁的內容對模型沒有價值。
				if(Status < 200 || Status > 299){
					return MkErr(EWebErr.HttpStatus, $"HTTP {Status} from {Cur}.");
				}

				// 5: 型別白名單。二進位內容當文字讀只會得到垃圾。
				var MediaType = Resp.Content.Headers.ContentType?.MediaType ?? "";
				if(!IsTextMediaType(MediaType)){
					return MkErr(
						EWebErr.NotText
						,$"Unsupported content type `{MediaType}` from {Cur}; accepted types are text/*, application/json, application/xml and application/xhtml+xml."
					);
				}
				var Charset = Resp.Content.Headers.ContentType?.CharSet;

				// 6: 邊讀邊計上限; 超過就停, 不把整份大檔讀進記憶體。
				var Buf = new MemoryStream();
				try{
					await using var Stream = await Resp.Content
						.ReadAsStreamAsync(Cts.Token)
						.ConfigureAwait(false);
					var Chunk = new u8[8192];
					while(true){
						var N = await Stream.ReadAsync(Chunk.AsMemory(), Cts.Token).ConfigureAwait(false);
						if(N == 0){
							break;
						}
						if(Buf.Length + N > Opt.MaxBytes){
							return MkErr(EWebErr.TooLarge, $"Response from {Cur} exceeds the {Opt.MaxBytes} byte limit.");
						}
						Buf.Write(Chunk, 0, N);
					}
				} catch(OperationCanceledException) when(Ct.IsCancellationRequested){
					throw;
				} catch(OperationCanceledException){
					return MkErr(EWebErr.Timeout, $"Reading {Cur} timed out after {Opt.Timeout}.");
				} catch(IOException Ex){
					return MkErr(EWebErr.Network, $"Failed to read response body from {Cur}: {Ex.Message}");
				}

				// 7: 依 charset 解碼; BOM 對人沒有意義, 去掉。
				var Text = MkEncoding(Charset).GetString(Buf.ToArray()).TrimStart('\uFEFF');
				return new WebFetchResult{
					Page = new WebPage{
						Status = Status,
						FinalUrl = Cur.ToString(),
						ContentType = MediaType,
						Text = Text,
					},
				};
			}
		}
	}

	public partial void Dispose(){
		Http.Dispose();
	}

	private static partial WebFetchResult MkErr(EWebErr Kind, str Msg){
		return new WebFetchResult{ Err = Kind, ErrMsg = Msg };
	}

	private static partial bool IsTextMediaType(str MediaType){
		// 缺 Content-Type 一律拒絕: 沒有型別就無法判斷是不是文字, 讀成亂碼比報錯更糟。
		if(str.IsNullOrWhiteSpace(MediaType)){
			return false;
		}
		// 1: 所有 text/* 都是文字。
		if(MediaType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)){
			return true;
		}
		// 2: 模型常讀的結構化文字。
		return str.Equals(MediaType, "application/json", StringComparison.OrdinalIgnoreCase)
			|| str.Equals(MediaType, "application/xml", StringComparison.OrdinalIgnoreCase)
			|| str.Equals(MediaType, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase);
	}

	private static partial Encoding MkEncoding(str? Charset){
		if(str.IsNullOrWhiteSpace(Charset)){
			return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
		}
		try{
			// charset 可能帶引號(`"utf-8"`), 去掉再查。
			return Encoding.GetEncoding(Charset.Trim().Trim('"'));
		} catch(Exception Ex) when (Ex is ArgumentException or NotSupportedException){
			// 認不得的編碼(例如 AOT 下未註冊的 code page)退回 UTF-8, 不因此讓抓取失敗。
			return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
		}
	}

	private static partial EWebErr ClassifyNet(HttpRequestException Ex){
		return Ex.HttpRequestError switch {
			HttpRequestError.NameResolutionError => EWebErr.Dns,
			HttpRequestError.InvalidResponse => EWebErr.Protocol,
			_ => EWebErr.Network,
		};
	}
}
