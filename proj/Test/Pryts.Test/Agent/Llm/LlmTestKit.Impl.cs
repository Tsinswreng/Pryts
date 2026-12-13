//Impl: 聲明見 LlmTestKit.cs。
namespace Pryts.Test.Agent.Llm;

using System.Text;
using Pryts.Client.Infra.Cfg;
using Pryts.Client.Net.Agent;
using Pryts.Core.Llm;
using Tsinswreng.CsCfg;

public static partial class LlmTestKit{
	public static partial SvcLlmOpenAi MkSvc(FakeHttpHandler Handler, OptLlmOpenAi? Opt){
		// 1: 配置用記憶體讀者。鍵名一律取 nameof, 免得改了鍵名測試卻還在讀舊路徑。
		var Cfg = new DictCfgReader();
		Cfg.Dict[nameof(KeysAppCfg.ApiBaseUrl)] = "http://fake.local";
		Cfg.Dict[nameof(KeysAppCfg.ApiKey)] = "test-key";
		Cfg.Dict[nameof(KeysAppCfg.Model)] = "test-model";

		// 2: 普通用例不需要重試; 需要重試的用例自己給 Opt, 否則失敗會被退避拖慢。
		var Svc = new SvcLlmOpenAi(Cfg, Handler);
		Svc.Opt = Opt ?? new OptLlmOpenAi{
			MaxRetries = 0,
			IdleTimeout = TimeSpan.FromSeconds(5),
			RetryBaseDelay = TimeSpan.FromMilliseconds(1),
			RetryMaxDelay = TimeSpan.FromMilliseconds(2),
		};
		return Svc;
	}

	public static partial str MkSse(params str[] Events){
		var Sb = new StringBuilder();
		foreach(var Ev in Events){
			Sb.Append("data: ").Append(Ev).Append("\n\n");
		}
		// 協議的結束標記; 缺了它, 實現會在串流尾自動補一條 Done。
		Sb.Append("data: [DONE]\n\n");
		return Sb.ToString();
	}

	public static partial async Task<IList<LlmChunk>> Collect(IAsyncEnumerable<LlmChunk> Stream, CT Ct){
		var Result = new List<LlmChunk>();
		await foreach(var Chunk in Stream.WithCancellation(Ct)){
			Result.Add(Chunk);
		}
		return Result;
	}

	public static partial str JoinText(IList<LlmChunk> Chunks, ELlmChunk Kind){
		var Sb = new StringBuilder();
		foreach(var Chunk in Chunks){
			if(Chunk.Kind == Kind){
				Sb.Append(Chunk.Text);
			}
		}
		return Sb.ToString();
	}

	public static partial IList<AccToolCall> AccumulateToolCalls(IList<LlmChunk> Chunks){
		var ByIndex = new SortedDictionary<i32, AccToolCall>();
		foreach(var Chunk in Chunks){
			if(Chunk.Kind != ELlmChunk.ToolCallDelta){
				continue;
			}
			var Index = Chunk.ToolIndex ?? 0;
			if(!ByIndex.TryGetValue(Index, out var Acc)){
				Acc = new AccToolCall{ Index = Index };
				ByIndex[Index] = Acc;
			}
			// 標識與函數名只在首個分片帶, 之後是 null; 不能拿 null 覆蓋已記下的值。
			if(!str.IsNullOrEmpty(Chunk.ToolCallId)){
				Acc.Id = Chunk.ToolCallId!;
			}
			if(!str.IsNullOrEmpty(Chunk.ToolName)){
				Acc.Name = Chunk.ToolName!;
			}
			Acc.ArgsJson += Chunk.ArgsDelta ?? "";
		}
		return [.. ByIndex.Values];
	}

	public static partial LlmChunk? FirstOf(IList<LlmChunk> Chunks, ELlmChunk Kind){
		foreach(var Chunk in Chunks){
			if(Chunk.Kind == Kind){
				return Chunk;
			}
		}
		return null;
	}
}
