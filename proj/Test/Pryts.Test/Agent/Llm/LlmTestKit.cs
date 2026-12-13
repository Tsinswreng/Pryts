namespace Pryts.Test.Agent.Llm;

using Pryts.Client.Net.Agent;
using Pryts.Core.Llm;
using Tsinswreng.CsCore;

[Doc("""
測試用的裝配與觀察工具。

*為何集中*: 每個用例都要「建接入器 → 回放串流 → 收集片段 → 斷言」,
把這四步收在一處, 用例本身只留與被測行為有關的內容。
""")]
public static partial class LlmTestKit{
	[Doc($$"""
	建一個接上假處理器的接入器。
	#Prm[{{nameof(Handler)}}][回放響應的假處理器。]
	#Prm[{{nameof(Opt)}}][重試與超時參數; 不給時關掉重試, 免得普通用例被退避拖慢。]
	#Rtn[配置齊全、不會碰真網路的接入器。]
	""")]
	public static partial SvcLlmOpenAi MkSvc(FakeHttpHandler Handler, OptLlmOpenAi? Opt = null);

	[Doc($$"""
	把若干條 `data` 內容串成一條完整的 SSE 響應, 末尾補 `[DONE]`。
	#Prm[{{nameof(Events)}}][每條 `data:` 的內容; 調用方給 JSON 字串或 `[DONE]` 之外的東西。]
	#Rtn[可直接當響應體回放的文字。]
	""")]
	public static partial str MkSse(params str[] Events);

	[Doc($$"""
	把整條串流收成列表; 取消時把 `OperationCanceledException` 原樣拋給呼叫方。
	#Prm[{{nameof(Stream)}}][被測的串流。]
	#Prm[{{nameof(Ct)}}][取消。]
	#Rtn[按到達順序的全部片段。]
	""")]
	public static partial Task<IList<LlmChunk>> Collect(IAsyncEnumerable<LlmChunk> Stream, CT Ct);

	[Doc("把指定種類的片段文字按到達順序接起來; 用來斷言「模型最終吐出了甚麼」。")]
	public static partial str JoinText(IList<LlmChunk> Chunks, ELlmChunk Kind);

	[Doc("按 `ToolIndex` 累積工具調用分片, 並按序號排序返回。")]
	public static partial IList<AccToolCall> AccumulateToolCalls(IList<LlmChunk> Chunks);

	[Doc("取第一條指定位元種類的片段; 沒有時回 null。")]
	public static partial LlmChunk? FirstOf(IList<LlmChunk> Chunks, ELlmChunk Kind);
}
