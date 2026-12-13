//Impl: 聲明見 ToolWebFetch.cs。
namespace Pryts.Biz.Agent.Web;

using System.Text;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

public partial class ToolWebFetch{
	public partial ToolWebFetch(SvcWebFetch Fetch){
		this.Fetch = Fetch;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct){
		// 權限說明: 本工具只讀網路, 沒有寫入或進程副作用, 只讀模式下照常放行。
		// 1: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if(A is null){
			return ToolOuts.Err(ArgErr!);
		}
		if(!A.TryGetStr("url", out var Url, out var E1)){
			return ToolOuts.Err(E1!);
		}

		// 2: 抓取; 失敗分類已經是人能讀懂的句子, 直接回填。
		var R = await Fetch.FetchAsync(Url, Ct).ConfigureAwait(false);
		if(!R.Ok){
			return ToolOuts.Err(R.ErrMsg!);
		}
		var Page = R.Page!;

		// 3: 轉可讀文本。只有 HTML 才去掉標籤: `text/plain`／JSON／XML 的內文
		//    本身可能含 `<`, 當成標籤解析會吃掉內容。
		var IsHtml = str.Equals(Page.ContentType, "text/html", StringComparison.OrdinalIgnoreCase)
			|| str.Equals(Page.ContentType, "application/xhtml+xml", StringComparison.OrdinalIgnoreCase);
		var Text = IsHtml ? HtmlText.ToText(Page.Text) : Page.Text;

		// 4: 字符上限。位元組上限在抓取器那層, 這裡防的是「2 MiB 的 HTML 轉出來仍然太長」。
		var Truncated = false;
		if(Text.Length > Fetch.Opt.MaxTextChars){
			Text = Text[..Fetch.Opt.MaxTextChars];
			Truncated = true;
		}

		// 5: 中繼資料 + 正文。模型引用來源時要的是最終位址。
		var Sb = new StringBuilder();
		Sb.Append("[url] ").Append(Page.FinalUrl).Append('\n');
		Sb.Append("[status] ").Append(Page.Status).Append('\n');
		Sb.Append("[content-type] ").Append(Page.ContentType).Append('\n');
		if(Truncated){
			Sb.Append("[truncated] text limited to ").Append(Fetch.Opt.MaxTextChars).Append(" characters\n");
		}
		Sb.Append('\n').Append(Text);
		return ToolOuts.Ok(Sb.ToString());
	}
}
