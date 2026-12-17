//Impl: 聲明見 ToolWebSearch.cs。
namespace Pryts.Biz.Agent.Web;

using System.Text;
using Pryts.Biz.Agent.Tools;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

public partial class ToolWebSearch{
	public partial ToolWebSearch(SvcWebSearch Search){
		this.Search = Search;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct){
		// 權限說明: 本工具只讀網路, 沒有寫入或進程副作用, 只讀模式下照常放行。
		// 1: 解析參數。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if(A is null){
			return ToolOuts.Err(ArgErr!);
		}
		if(!A.TryGetStr("query", out var Query, out var E1)){
			return ToolOuts.Err(E1!);
		}
		// 默認條數是工具層參數(宣告裏寫明 defaults to 10); 後端仍會夾到自己的硬上限。
		if(!A.TryGetI64("limit", DefaultLimit, out var LimitRaw, out var E2)){
			return ToolOuts.Err(E2!);
		}
		var Limit = (i32)LimitRaw;

		// 2: 搜尋; 失敗分類已經是人能讀懂的句子, 直接回填。
		var R = await Search.SearchAsync(Query, Limit, Ct).ConfigureAwait(false);
		if(!R.Ok){
			return ToolOuts.Err(R.ErrMsg!);
		}

		// 3: 沒有結果不是失敗: 明確告訴模型「這組關鍵詞沒東西」, 讓它換詞重試。
		if(R.Hits.Count == 0){
			return ToolOuts.Ok($"No results found for `{Query}`.");
		}

		// 4: 每條三行, 條間空行; 摘要可能被供應商截斷, 原樣保留。
		var Sb = new StringBuilder();
		Sb.Append("Search results for `").Append(Query).Append("`:\n");
		for(var I = 0; I < R.Hits.Count; I++){
			var Hit = R.Hits[I];
			Sb.Append('\n').Append(I + 1).Append(". ").Append(Hit.Title).Append('\n');
			Sb.Append("   ").Append(Hit.Url).Append('\n');
			if(Hit.Snippet.Length > 0){
				Sb.Append("   ").Append(Hit.Snippet).Append('\n');
			}
		}
		return ToolOuts.Ok(Sb.ToString());
	}
}
