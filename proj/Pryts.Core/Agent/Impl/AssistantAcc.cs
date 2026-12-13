namespace Pryts.Core.Agent;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
一步模型回覆的累積器：把串流片段拼成「一條可提交的助手訊息」。

*為何要有它*: 串流是增量，日誌只收已提交事實。文字要拼、工具調用要按 ToolIndex 歸屬、
用量要取最後一次結算；這些規則若散在循環裡，重試或改協議時很容易漏掉一種片段。

*為何不拋錯*: Error 片段由呼叫方轉成例外並決定是重試還是結束本輪；
累積器只負責把能收的內容收好，讓取消時還拿得到已生成的正文。
""")]
public class AssistantAcc {
	[Doc("正文緩衝。")]
	public StringBuilder TextBuf { get; set; } = new();

	[Doc("思考內容緩衝；供應商沒有思考內容時為空。")]
	public StringBuilder ThinkingBuf { get; set; } = new();

	[Doc("""
	按 ToolIndex 歸屬的工具調用。
	*為何用 SortedDictionary*: 供應商保證同一序號的分片按序到來，但同一回覆裡多個調用
	的首片順序不一定嚴格遞增；用有序表後提交時按序號排，日誌與回填順序才穩定。
	""")]
	public SortedDictionary<i32, AccToolCall> ToolCallMap { get; set; } = new();

	[Doc("輸入 token 數；供應商沒給時為 null。")]
	public i64? InTokens { get; set; }
	[Doc("輸出 token 數；供應商沒給時為 null。")]
	public i64? OutTokens { get; set; }
	[Doc("快取命中的輸入 token 數；供應商沒給時為 null。")]
	public i64? CacheHitTokens { get; set; }

	[Doc("Done 片段帶的供應商停止原因；沒有 Done 時為 null。")]
	public str? ProviderStopReason { get; set; }

	[Doc("是否收到過任何用量數字。")]
	public bool HasUsage {
		get {
			return InTokens is not null || OutTokens is not null || CacheHitTokens is not null;
		}
	}

	[Doc("目前累積到的正文；取消時用它把未提交內容留在日誌。")]
	public str Text {
		get {
			return TextBuf.ToString();
		}
	}

	[Doc("目前累積到的思考內容；空時回 null，避免日誌裡出現無意義的空字串。")]
	public str? Thinking {
		get {
			return ThinkingBuf.Length == 0 ? null : ThinkingBuf.ToString();
		}
	}

	[Doc($$"""
	收下一個串流片段。
	#Prm[{{nameof(Chunk)}}][供應商給的片段。]
	""")]
	public void Accept(LlmChunk Chunk) {
		switch (Chunk.Kind) {
			case ELlmChunk.Text:
				if (Chunk.Text is not null) {
					TextBuf.Append(Chunk.Text);
				}
				break;

			case ELlmChunk.Thinking:
				if (Chunk.Text is not null) {
					ThinkingBuf.Append(Chunk.Text);
				}
				break;

			case ELlmChunk.ToolCallDelta: {
				// 沒帶序號的片段歸到 0：有些供應商在一次回覆只有單一調用時省略 index。
				var Idx = Chunk.ToolIndex ?? 0;
				if (!ToolCallMap.TryGetValue(Idx, out var Acc)) {
					Acc = new AccToolCall();
					ToolCallMap[Idx] = Acc;
				}
				// id 與名稱通常只在首片出現；後續分片若又帶了值，以先到的為準，
				// 因為那是這次調用的身份，後到的多半是重複或噪音。
				Acc.Id ??= Chunk.ToolCallId;
				Acc.Name ??= Chunk.ToolName;
				if (Chunk.ArgsDelta is not null) {
					Acc.ArgsJson.Append(Chunk.ArgsDelta);
				}
				break;
			}

			case ELlmChunk.Usage:
				// 用量可能中途出現、也可能多次出現；取最後一次有值的結算。
				if (Chunk.InTokens is not null) {
					InTokens = Chunk.InTokens;
				}
				if (Chunk.OutTokens is not null) {
					OutTokens = Chunk.OutTokens;
				}
				if (Chunk.CacheHitTokens is not null) {
					CacheHitTokens = Chunk.CacheHitTokens;
				}
				break;

			case ELlmChunk.Done:
				ProviderStopReason = Chunk.StopReason;
				break;

			case ELlmChunk.Error:
				// 由呼叫方負責轉成例外；累積器不決定重試策略。
				break;

			default:
				break;
		}
	}

	[Doc($$"""
	把累積結果整理成模型要求的工具調用清單。

	#Rtn[按序號排序的調用；沒有調用時是空清單。]
	""")]
	public IList<ToolCall> Calls() {
		var R = new List<ToolCall>(ToolCallMap.Count);
		foreach (var (_, Acc) in ToolCallMap) {
			// 沒有名稱的調用無從執行，但仍然要回填一條失敗結果，
			// 否則模型歷史裡會留下一個永遠沒有回應的 tool_call。
			R.Add(new ToolCall {
				// 供應商沒給 id 時自己造一個：ToolResult 要靠它對回調用。
				Id = str.IsNullOrWhiteSpace(Acc.Id) ? "call_" + SessEvMk.NewId() : Acc.Id!,
				Name = Acc.Name ?? "",
				// 沒帶參數時給空物件，讓工具層拿到合法 JSON 而不是空字串。
				ArgsJson = Acc.ArgsJson.Length == 0 ? "{}" : Acc.ArgsJson.ToString(),
			});
		}
		return R;
	}
}

[Doc("單個工具調用的累積狀態；由 AssistantAcc 按 ToolIndex 管理。")]
public class AccToolCall {
	[Doc("調用標識；供應商只在首片帶。")]
	public str? Id { get; set; }

	[Doc("工具名；供應商只在首片帶。")]
	public str? Name { get; set; }

	[Doc("參數 JSON 的碎片，按到達順序拼接。")]
	public StringBuilder ArgsJson { get; set; } = new();
}
