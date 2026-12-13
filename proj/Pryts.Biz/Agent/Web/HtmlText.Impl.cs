//Impl: 聲明見 HtmlText.cs。
namespace Pryts.Biz.Agent.Web;

using System.Globalization;
using System.Text;

public static partial class HtmlText{
	public static partial IEnumerable<HtmlPiece> Split(str Html){
		if(str.IsNullOrEmpty(Html)){
			yield break;
		}

		var Pos = 0;
		while(Pos < Html.Length){
			// 1: 找下一個標籤的起點; 之前的都是文字節點。
			var Lt = Html.IndexOf('<', Pos);
			if(Lt < 0){
				yield return MkText(Html[Pos..]);
				yield break;
			}
			if(Lt > Pos){
				yield return MkText(Html[Pos..Lt]);
			}

			// 2: 註釋與宣告不是內容, 整段跳過。
			if(IsAt(Html, Lt, "<!--")){
				var End = Html.IndexOf("-->", Lt + 4, StringComparison.Ordinal);
				Pos = End < 0 ? Html.Length : End + 3;
				continue;
			}
			if(IsAt(Html, Lt, "<!") || IsAt(Html, Lt, "<?")){
				var End = Html.IndexOf('>', Lt + 2);
				Pos = End < 0 ? Html.Length : End + 1;
				continue;
			}

			// 3: 認標籤名。`<` 後面不是名字字元時, 這個 `<` 只是普通文字。
			var IsEnd = Lt + 1 < Html.Length && Html[Lt + 1] == '/';
			var NameStart = IsEnd ? Lt + 2 : Lt + 1;
			var NameEnd = NameStart;
			while(NameEnd < Html.Length && IsNameChar(Html[NameEnd])){
				NameEnd++;
			}
			if(NameEnd == NameStart){
				yield return MkText("<");
				Pos = Lt + 1;
				continue;
			}
			var Name = Html[NameStart..NameEnd].ToLowerInvariant();

			// 4: 找標籤結尾。屬性值裡可能有 `>`, 故要認引號。
			var Close = FindTagEnd(Html, NameEnd);
			var Inner = Html[NameEnd..Close];
			var SelfClosing = false;
			var Trimmed = Inner.TrimEnd();
			if(Trimmed.EndsWith('/')){
				SelfClosing = true;
				Inner = Trimmed[..^1];
			}
			Pos = Close + 1;

			// 5: script／style 的內容是原始碼, 不是可見文字; 連同結束標籤整段丟棄。
			if(!IsEnd && (Name == "script" || Name == "style")){
				var CloseTag = "</" + Name;
				var End = Html.IndexOf(CloseTag, Pos, StringComparison.OrdinalIgnoreCase);
				if(End < 0){
					Pos = Html.Length;
				} else {
					var Gt = Html.IndexOf('>', End);
					Pos = Gt < 0 ? Html.Length : Gt + 1;
				}
				yield return new HtmlPiece{ IsTag = true, Name = Name, Inner = Inner };
				continue;
			}

			yield return new HtmlPiece{
				IsTag = true,
				IsEndTag = IsEnd,
				SelfClosing = SelfClosing,
				Name = Name,
				Inner = Inner,
			};
		}
	}

	public static partial str ToText(str Html){
		var Sb = new StringBuilder();
		var AnchorStart = -1;
		str? AnchorHref = null;

		foreach(var Piece in Split(Html)){
			// 1: 文字節點。實體在這裡解, 標籤只影響分段。
			if(!Piece.IsTag){
				Sb.Append(DecodeEntities(Piece.Inner));
				continue;
			}

			// 2: 結束標籤: 收掉行內連結的 URL, 並在區塊結尾斷行。
			if(Piece.IsEndTag){
				if(Piece.Name == "a" && AnchorStart >= 0){
					AppendAnchor(Sb, AnchorStart, AnchorHref);
					AnchorStart = -1;
					AnchorHref = null;
				}
				if(IsMajorBlock(Piece.Name) || Piece.Name == "li"){
					AppendNewline(Sb, IsMajorBlock(Piece.Name) ? 2 : 1);
				}
				continue;
			}

			// 3: 空元素直接產生對應的排版。
			if(Piece.Name == "br"){
				AppendNewline(Sb, 1);
				continue;
			}
			if(Piece.Name == "hr"){
				AppendNewline(Sb, 2);
				Sb.Append("---");
				AppendNewline(Sb, 2);
				continue;
			}
			if(Piece.Name == "li"){
				AppendNewline(Sb, 1);
				Sb.Append("- ");
				continue;
			}

			// 4: 行內連結: 記下起點與 href, 等 `</a>` 時把網址接在文字後面。
			if(Piece.Name == "a"){
				AnchorStart = Sb.Length;
				AnchorHref = TryGetAttr(Piece.Inner, "href");
				continue;
			}

			// 5: 其餘區塊元素只負責分段。
			if(IsMajorBlock(Piece.Name)){
				AppendNewline(Sb, 2);
			}
		}

		// 6: 沒收尾的 `<a>` 也要把網址補上, 否則連結資訊就丟了。
		if(AnchorStart >= 0){
			AppendAnchor(Sb, AnchorStart, AnchorHref);
		}
		return Normalize(Sb.ToString());
	}

	public static partial str StripTags(str Html){
		var Sb = new StringBuilder();
		foreach(var Piece in Split(Html)){
			if(!Piece.IsTag){
				Sb.Append(Piece.Inner);
			}
		}

		// 摘要要單行: 所有空白都摺成一個空格。
		var Raw = DecodeEntities(Sb.ToString());
		var Out = new StringBuilder(Raw.Length);
		var PendingSpace = false;
		foreach(var C in Raw){
			if(char.IsWhiteSpace(C)){
				PendingSpace = true;
				continue;
			}
			if(PendingSpace && Out.Length > 0){
				Out.Append(' ');
			}
			PendingSpace = false;
			Out.Append(C);
		}
		return Out.ToString();
	}

	public static partial str DecodeEntities(str Text){
		if(str.IsNullOrEmpty(Text) || Text.IndexOf('&') < 0){
			return Text;
		}

		var Sb = new StringBuilder(Text.Length);
		var I = 0;
		while(I < Text.Length){
			if(Text[I] != '&'){
				Sb.Append(Text[I]);
				I++;
				continue;
			}

			// 實體不會太長; 找不到分號或離太遠就當普通 `&`。
			var Semi = Text.IndexOf(';', I + 1);
			if(Semi < 0 || Semi - I > 12){
				Sb.Append('&');
				I++;
				continue;
			}
			var Body = Text[(I + 1)..Semi];
			var Repl = Body switch {
				"amp" => "&",
				"lt" => "<",
				"gt" => ">",
				"quot" => "\"",
				"apos" => "'",
				"nbsp" => " ",
				_ => (str?)null,
			};
			// 數值實體: `&#123;` 與 `&#x1F600;`。
			if(Repl is null && Body.Length > 1 && Body[0] == '#'){
				var IsHex = Body[1] is 'x' or 'X';
				var Digits = IsHex ? Body[2..] : Body[1..];
				var Ok = IsHex
					? i32.TryParse(Digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var Code)
					: i32.TryParse(Digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out Code);
				if(Ok && Code > 0 && Code <= 0x10FFFF){
					Repl = char.ConvertFromUtf32(Code);
				}
			}
			if(Repl is null){
				Sb.Append('&');
				I++;
				continue;
			}
			Sb.Append(Repl);
			I = Semi + 1;
		}
		return Sb.ToString();
	}

	public static partial str? TryGetAttr(str Inner, str Name){
		var I = 0;
		while(I < Inner.Length){
			// 1: 跳過屬性之間的分隔。
			while(I < Inner.Length && (char.IsWhiteSpace(Inner[I]) || Inner[I] == '/')){
				I++;
			}
			if(I >= Inner.Length){
				break;
			}

			// 2: 取屬性名。
			var NameStart = I;
			while(I < Inner.Length && !char.IsWhiteSpace(Inner[I]) && Inner[I] != '=' && Inner[I] != '/'){
				I++;
			}
			var Attr = Inner[NameStart..I];
			while(I < Inner.Length && char.IsWhiteSpace(Inner[I])){
				I++;
			}

			// 3: 無值屬性(`disabled` 這類)也算找到了, 值為空串。
			if(I >= Inner.Length || Inner[I] != '='){
				if(str.Equals(Attr, Name, StringComparison.OrdinalIgnoreCase)){
					return "";
				}
				continue;
			}
			I++;
			while(I < Inner.Length && char.IsWhiteSpace(Inner[I])){
				I++;
			}
			if(I >= Inner.Length){
				break;
			}

			// 4: 取屬性值; 引號可省, 有引號時 `>` 與空白都在值裡。
			str Value;
			var Quote = Inner[I];
			if(Quote == '"' || Quote == '\''){
				I++;
				var ValueStart = I;
				while(I < Inner.Length && Inner[I] != Quote){
					I++;
				}
				Value = Inner[ValueStart..I];
				if(I < Inner.Length){
					I++;
				}
			} else {
				var ValueStart = I;
				while(I < Inner.Length && !char.IsWhiteSpace(Inner[I])){
					I++;
				}
				Value = Inner[ValueStart..I];
			}
			if(str.Equals(Attr, Name, StringComparison.OrdinalIgnoreCase)){
				return DecodeEntities(Value);
			}
		}
		return null;
	}

	private static partial i32 FindTagEnd(str Html, i32 From){
		var Quote = '\0';
		for(var I = From; I < Html.Length; I++){
			var C = Html[I];
			if(Quote != '\0'){
				if(C == Quote){
					Quote = '\0';
				}
				continue;
			}
			if(C == '"' || C == '\''){
				Quote = C;
				continue;
			}
			if(C == '>'){
				return I;
			}
		}
		// 沒有結尾的 `>`: 當作到字串尾, 交給上層收尾。
		return Html.Length;
	}

	private static partial str Normalize(str Text){
		var Sb = new StringBuilder(Text.Length);
		var Newlines = 0;
		var LastWasSpace = false;
		foreach(var RawC in Text){
			var C = RawC == '\r' ? '\n' : RawC;

			// 1: 換行最多連續兩個; 段落之間留一個空行就夠讀。
			if(C == '\n'){
				Newlines++;
				if(Newlines <= 2){
					Sb.Append('\n');
				}
				LastWasSpace = false;
				continue;
			}

			// 2: 空白摺疊成單個空格, 且不落在行首。
			if(C == ' ' || C == '\t' || C == '\u00A0'){
				if(LastWasSpace || Sb.Length == 0 || Sb[^1] == '\n'){
					continue;
				}
				Sb.Append(' ');
				LastWasSpace = true;
				continue;
			}

			Newlines = 0;
			LastWasSpace = false;
			Sb.Append(C);
		}
		return Sb.ToString().Trim();
	}

	private static partial bool IsMajorBlock(str Name){
		var R = Name switch {
			"p" or "div" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6"
			or "blockquote" or "pre" or "ul" or "ol" or "table" or "thead" or "tbody" or "tfoot"
			or "section" or "article" or "header" or "footer" or "main" or "nav" or "aside"
			or "form" or "fieldset" or "dl" or "figure" or "figcaption" or "address" => true,
			_ => false,
		};
		return R;
	}

	private static partial void AppendAnchor(StringBuilder Sb, i32 AnchorStart, str? Href){
		// 沒有 href 的錨點只是命名位置, 沒有可展開的東西。
		if(AnchorStart < 0 || AnchorStart > Sb.Length || str.IsNullOrEmpty(Href)){
			return;
		}
		var Text = Sb.ToString(AnchorStart, Sb.Length - AnchorStart).Trim();
		// 文字本身就是網址時不重複(`<a href="x">x</a>` 只留一份)。
		if(Text.Length == 0){
			Sb.Append(Href);
			return;
		}
		if(str.Equals(Text, Href, StringComparison.Ordinal)){
			return;
		}
		Sb.Append(" (").Append(Href).Append(')');
	}

	private static partial void AppendNewline(StringBuilder Sb, i32 Count){
		if(Count <= 0 || Sb.Length == 0){
			return;
		}
		var Existing = 0;
		for(var I = Sb.Length - 1; I >= 0 && Sb[I] == '\n'; I--){
			Existing++;
		}
		if(Existing >= Count){
			return;
		}
		Sb.Append('\n', Count - Existing);
	}

	private static partial HtmlPiece MkText(str Text){
		return new HtmlPiece{ IsTag = false, Inner = Text };
	}

	private static partial bool IsNameChar(char C){
		return char.IsLetterOrDigit(C) || C == '-' || C == '_' || C == ':' || C == '.';
	}

	private static partial bool IsAt(str Html, i32 At, str Prefix){
		if(At < 0 || At + Prefix.Length > Html.Length){
			return false;
		}
		return str.CompareOrdinal(Html, At, Prefix, 0, Prefix.Length) == 0;
	}
}
