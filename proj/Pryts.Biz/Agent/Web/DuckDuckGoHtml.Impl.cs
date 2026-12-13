//Impl: 聲明見 DuckDuckGoHtml.cs。
namespace Pryts.Biz.Agent.Web;

using System.Text.RegularExpressions;

public static partial class DuckDuckGoHtml{
	public static partial IList<WebSearchHit> ParseResults(str Html, str BaseUrl){
		var Hits = new List<WebSearchHit>();
		if(str.IsNullOrEmpty(Html)){
			return Hits;
		}

		WebSearchHit? Cur = null;
		foreach(Match M in AnchorRx.Matches(Html)){
			var Attrs = M.Groups["attrs"].Value;
			var Cls = HtmlText.TryGetAttr(Attrs, "class") ?? "";

			// 1: 標題錨點開一條新結果。
			if(Cls.Contains(TitleClass, StringComparison.Ordinal)){
				var Href = HtmlText.TryGetAttr(Attrs, "href") ?? "";
				var Url = NormalizeUrl(Href, BaseUrl);
				// 沒有網址的節點(廣告位、站內導航)不算結果, 免得模型拿到點不開的連結。
				if(Url.Length == 0){
					Cur = null;
					continue;
				}
				Cur = new WebSearchHit{
					Title = HtmlText.StripTags(M.Groups["inner"].Value),
					Url = Url,
				};
				Hits.Add(Cur);
				continue;
			}

			// 2: 摘要錨點接到最近一條結果上; 摘要可能被供應商截斷, 原樣保留省略號。
			if(Cls.Contains(SnippetClass, StringComparison.Ordinal) && Cur is not null && Cur.Snippet.Length == 0){
				Cur.Snippet = HtmlText.StripTags(M.Groups["inner"].Value);
			}
		}
		return Hits;
	}

	public static partial str NormalizeUrl(str Href, str BaseUrl){
		if(str.IsNullOrWhiteSpace(Href)){
			return "";
		}
		var Raw = Href.Trim();

		// 1: 協議相對(`//host/path`): 結果頁是 https, 直接補 https。
		if(Raw.StartsWith("//", StringComparison.Ordinal)){
			Raw = "https:" + Raw;
		}

		// 2: DuckDuckGo 的跳轉鏈: 真正的網址在 `uddg` 參數裡(已編碼)。
		if(TryUnwrapRedirect(Raw, out var Unwrapped)){
			return Unwrapped;
		}

		// 3: 已是絕對網址。
		if(Uri.TryCreate(Raw, UriKind.Absolute, out var Abs)){
			return Abs.ToString();
		}

		// 4: 相對路徑以結果頁為基準還原。
		if(Uri.TryCreate(BaseUrl, UriKind.Absolute, out var Base) && Uri.TryCreate(Base, Raw, out var Rel)){
			return Rel.ToString();
		}
		return Raw;
	}

	private static partial bool TryUnwrapRedirect(str Url, out str Result){
		Result = "";
		if(!Url.Contains("/l/", StringComparison.Ordinal)){
			return false;
		}
		var Q = Url.IndexOf('?');
		if(Q < 0){
			return false;
		}
		foreach(var Pair in Url[(Q + 1)..].Split('&')){
			var Eq = Pair.IndexOf('=');
			if(Eq <= 0){
				continue;
			}
			if(!str.Equals(Pair[..Eq], "uddg", StringComparison.Ordinal)){
				continue;
			}
			var Encoded = Pair[(Eq + 1)..];
			try{
				Result = Uri.UnescapeDataString(Encoded);
			} catch(UriFormatException){
				// 編碼壞掉時原樣帶出, 至少不是空字串。
				Result = Encoded;
			}
			return Result.Length > 0;
		}
		return false;
	}
}
