//Impl: 聲明見 SvcWebFetch.cs。
namespace Pryts.Biz.Agent.Web;

using System.Net;
using System.Net.Sockets;
using System.Text;
using Pryts.Core;

public partial class SvcWebFetch{
	[Doc("請求帶的 Accept; 明確說出只收文字, 讓伺服器不必回二進位。")]
	private const str AcceptHeader = "text/*, application/xhtml+xml, application/json, application/xml, */*;q=0.5";

	static SvcWebFetch(){
		// GBK／GB18030 等東亞編碼不在內建集合裡, 要註冊 code page provider。
		// *AOT*: 這個 provider 由本類靜態引用, 修剪器不會把它裁掉; 萬一執行時仍取不到,
		// MkEncoding 會退回 UTF-8 並記警告(明確不支援, 而不是給亂碼)。
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	public partial SvcWebFetch(){
		// 自動重定向關掉: 最終位址與跳數由本類掌握。
		Http = new HttpClient(new SocketsHttpHandler{
			AllowAutoRedirect = false,
			AutomaticDecompression = DecompressionMethods.None,
			// 連線層再驗一次: 檢查與連線用同一個已解析的 IP, 不給 DNS rebinding 留空隙。
			ConnectCallback = ConnectAsync,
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
			// 2.5: 每一跳都先檢查目標位址, 再發請求。
			//      只檢查 scheme 不夠: 提示注入可以把 URL 指到 169.254.169.254 或內網位址,
			//      模型會把讀到的內容寫進會話。重定向後 Cur 變了, 故檢查放在迴圈開頭。
			if(await CheckTargetAsync(Cur, Cts.Token).ConfigureAwait(false) is { } GuardErr){
				return GuardErr;
			}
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
			} catch(BlockedAddressException Blocked){
				return MkErr(
					EWebErr.ForbiddenAddress
					,$"Refusing to fetch `{Cur}`: `{Blocked.Address}` is a private, loopback, link-local or reserved address."
				);
			} catch(HttpRequestException Ex){
				// 連線回調擋下的位址: 依實作版本可能被包進 HttpRequestException, 兩種都認。
				if(Ex.InnerException is BlockedAddressException Inner){
					return MkErr(
						EWebErr.ForbiddenAddress
						,$"Refusing to fetch `{Cur}`: `{Inner.Address}` is a private, loopback, link-local or reserved address."
					);
				}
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
			// 認不得的編碼(例如 AOT 下未註冊的 code page)退回 UTF-8, 不因此讓抓取失敗;
			// 但要留痕: 使用者看到亂碼時, 日誌裡要能查到是「編碼不支援」而不是頁面壞了。
			AppLog.Warn($"Unsupported charset `{Charset}` in response; falling back to UTF-8.");
			return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
		}
	}

	private partial async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext Ctx, CT Ct){
		var Host = Ctx.DnsEndPoint.Host;
		var Port = Ctx.DnsEndPoint.Port;

		// 1: 解析。主機名與 IP 字面值分開處理: 字面值不需要 DNS。
		IPAddress[] Addrs;
		if(IPAddress.TryParse(Host, out var Literal)){
			Addrs = [Literal];
		} else {
			try{
				Addrs = await Dns.GetHostAddressesAsync(Host, Ct).ConfigureAwait(false);
			} catch(OperationCanceledException){
				throw;
			} catch(Exception Ex) when (
				Ex is SocketException or ArgumentException or InvalidOperationException
			){
				throw new HttpRequestException(
					HttpRequestError.NameResolutionError
					,$"DNS lookup for `{Host}` failed: {Ex.Message}"
					,Ex
				);
			}
		}
		if(Addrs.Length == 0){
			throw new HttpRequestException(
				HttpRequestError.NameResolutionError
				,$"DNS lookup for `{Host}` returned no address."
			);
		}

		// 2: 挑位址並檢查。挑中的那個就是等一下要連的, 中間不再解析一次。
		var Chosen = Addrs[0];
		foreach(var Addr in Addrs){
			if(!IsBlockedAddress(Addr)){
				Chosen = Addr;
				break;
			}
		}
		if(!Opt.AllowPrivate && IsBlockedAddress(Chosen)){
			throw new BlockedAddressException(Chosen);
		}

		// 3: 用已驗證的 IP 建立連線。
		var Sock = new Socket(Chosen.AddressFamily, SocketType.Stream, ProtocolType.Tcp){ NoDelay = true };
		try{
			await Sock.ConnectAsync(new IPEndPoint(Chosen, Port), Ct).ConfigureAwait(false);
			return new NetworkStream(Sock, ownsSocket: true);
		} catch{
			Sock.Dispose();
			throw;
		}
	}

	[Doc("連線回調擋下私網位址時拋的例外; 由 `FetchAsync` 轉成 ForbiddenAddress 分類。")]
	private sealed class BlockedAddressException(IPAddress Address) : Exception(
		$"Blocked address: {Address}"
	){
		[Doc("被擋下的位址。")]
		public IPAddress Address {get;} = Address;
	}

	private partial async Task<WebFetchResult?> CheckTargetAsync(Uri Url, CT Ct){
		// 顯式放行時完全跳過; 這是留給本機除錯與隔離內網的逃生口。
		if(Opt.AllowPrivate){
			return null;
		}
		if(str.IsNullOrWhiteSpace(Url.Host)){
			return MkErr(EWebErr.InvalidUrl, $"Invalid URL `{Url}`: no host.");
		}

		IPAddress[] Addrs;
		try{
			Addrs = await Dns.GetHostAddressesAsync(Url.DnsSafeHost, Ct).ConfigureAwait(false);
		}
		catch(OperationCanceledException) when(Ct.IsCancellationRequested){
			throw;
		}
		catch(Exception Ex) when (
			Ex is System.Net.Sockets.SocketException
			or ArgumentException
			or InvalidOperationException
		){
			return MkErr(EWebErr.Dns, $"DNS lookup for `{Url.Host}` failed: {Ex.Message}");
		}
		if(Addrs.Length == 0){
			return MkErr(EWebErr.Dns, $"DNS lookup for `{Url.Host}` returned no address.");
		}
		foreach(var Addr in Addrs){
			if(IsBlockedAddress(Addr)){
				return MkErr(
					EWebErr.ForbiddenAddress
					,$"Refusing to fetch `{Url}`: `{Addr}` is a private, loopback, link-local or reserved address."
				);
			}
		}
		return null;
	}

	public static partial bool IsBlockedAddress(IPAddress Addr){
		// 1: IPv4 對映位址先還原成 IPv4, 否則會繞過下面的網段判斷。
		var A = Addr.IsIPv4MappedToIPv6 ? Addr.MapToIPv4() : Addr;

		// 2: IPv4 網段。0/8 與 127/8 都是本機, 10/8、172.16/12、192.168/16 是私網,
		//    169.254/16 是連結本地, 100.64/10 是電信級 NAT(在雲環境常被當內網)。
		if(A.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork){
			var B = A.GetAddressBytes();
			return B[0] switch {
				0 => true,
				10 => true,
				127 => true,
				100 => B[1] >= 64 && B[1] <= 127,
				169 => B[1] == 254,
				172 => B[1] >= 16 && B[1] <= 31,
				192 => B[1] == 168,
				_ => false,
			};
		}

		// 3: IPv6 網段。::1 迴環、:: 未指定、fe80::/10 連結本地、fec0::/10 站點本地、
		//    fc00::/7 唯一本地(fd00:: 等)。
		if(A.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6){
			if(A.Equals(IPAddress.IPv6Loopback) || A.Equals(IPAddress.IPv6Any)){
				return true;
			}
			if(A.IsIPv6LinkLocal || A.IsIPv6SiteLocal){
				return true;
			}
			var B = A.GetAddressBytes();
			return (B[0] & 0xFE) == 0xFC;
		}
		return false;
	}

	private static partial EWebErr ClassifyNet(HttpRequestException Ex){
		return Ex.HttpRequestError switch {
			HttpRequestError.NameResolutionError => EWebErr.Dns,
			HttpRequestError.InvalidResponse => EWebErr.Protocol,
			_ => EWebErr.Network,
		};
	}
}
