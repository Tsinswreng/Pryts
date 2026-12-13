namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Pryts.Biz.Agent.Session;
using Pryts.Biz.Agent.Prompt;
using Pryts.Biz.Agent.Compact;

// 實現文件：只放 EngineTestKit 各成員的實現，聲明見 EngineTestKit.cs。

public static partial class EngineTestKit {

	public static partial EngineEnv MkEnv(
		i32 MaxSteps,
		i32 CompactThreshold,
		EPermMode Perm
	) {
		var Env = new EngineEnv {
			BaseDir = MkTmpDir(),
		};
		// 1: 工作目錄獨立於應用儲存區：說明檔與技能掃描只該看到這個目錄裡的東西，
		//    不該意外讀到執行測試那台機器上的 AGENTS.md。
		Env.Cwd = Path.Combine(Env.BaseDir, "cwd");
		Directory.CreateDirectory(Env.Cwd);

		// 2: 配置與儲存區。
		Env.BaseDirMgr.Dir = Env.BaseDir;
		Env.Cfg._Cur = new AgentCfg {
			MaxSteps = MaxSteps,
			CompactThreshold = CompactThreshold,
			PermMode = Perm,
			Model = "fake-model",
		};
		Env.Store = new SvcSessionStore(Env.BaseDirMgr);

		// 3: 服務。提示組裝與壓縮器共用同一份存儲與假模型，故斷言看到的是同一條日誌。
		Env.PromptBuilder = new SvcPromptBuilder(Env.Store, Env.Tools);
		Env.Compactor = new SvcCompactor(Env.Store, Env.Llm, Env.Cfg);
		Env.Agent = new SvcAgent(
			Env.Store,
			Env.PromptBuilder,
			Env.Compactor,
			Env.Llm,
			Env.Tools,
			new SvcPerm(Env.Cfg),
			Env.Cfg
		);
		// 標題生成默認關掉：它會在每輪結束後多打一次模型，
		// 讓各用例的假模型腳本與請求計數變得難以預測。標題本身由 TestFork 單獨覆蓋。
		Env.Agent.TitleGen = null;
		return Env;
	}

	public static partial str MkTmpDir() {
		// 用 ULID 而不是隨機 Guid：可排序，失敗時留下的目錄也看得出先後。
		var Dir = Path.Combine(
			Path.GetTempPath(),
			"pryts-engine-test",
			Pryts.Core.Session.SessEvMk.NewId()
		);
		Directory.CreateDirectory(Dir);
		return Dir;
	}

	public static partial async Task<IList<Pryts.Core.Session.SessEv>> ReadAll(
		Pryts.Core.Session.ISessionStore Store, str SessId
	) {
		var R = new List<Pryts.Core.Session.SessEv>();
		await foreach (var Ev in Store.Read(SessId, CancellationToken.None)) {
			R.Add(Ev);
		}
		return R;
	}

	public static partial str TypeSeq(IList<Pryts.Core.Session.SessEv> Evs) {
		return string.Join(",", Evs.Select(x => x.Type.ToString()));
	}

	public static partial Pryts.Core.Llm.LlmChunk ChunkText(str Text) {
		return new Pryts.Core.Llm.LlmChunk { Kind = Pryts.Core.Llm.ELlmChunk.Text, Text = Text };
	}

	public static partial Pryts.Core.Llm.LlmChunk ChunkThinking(str Text) {
		return new Pryts.Core.Llm.LlmChunk { Kind = Pryts.Core.Llm.ELlmChunk.Thinking, Text = Text };
	}

	public static partial Pryts.Core.Llm.LlmChunk ChunkTool(
		i32 Index, str? Id, str? Name, str? ArgsDelta
	) {
		return new Pryts.Core.Llm.LlmChunk {
			Kind = Pryts.Core.Llm.ELlmChunk.ToolCallDelta,
			ToolIndex = Index,
			ToolCallId = Id,
			ToolName = Name,
			ArgsDelta = ArgsDelta,
		};
	}

	public static partial Pryts.Core.Llm.LlmChunk ChunkUsage(i64 In, i64 Out, i64? Cache) {
		return new Pryts.Core.Llm.LlmChunk {
			Kind = Pryts.Core.Llm.ELlmChunk.Usage,
			InTokens = In,
			OutTokens = Out,
			CacheHitTokens = Cache,
		};
	}

	public static partial Pryts.Core.Llm.LlmChunk ChunkDone(str? StopReason) {
		return new Pryts.Core.Llm.LlmChunk {
			Kind = Pryts.Core.Llm.ELlmChunk.Done,
			StopReason = StopReason,
		};
	}

	public static partial Pryts.Core.Llm.LlmChunk ChunkError(str ErrMsg) {
		return new Pryts.Core.Llm.LlmChunk {
			Kind = Pryts.Core.Llm.ELlmChunk.Error,
			ErrMsg = ErrMsg,
		};
	}

	public static partial void TryDelete(str Dir) {
		if (str.IsNullOrWhiteSpace(Dir) || !Directory.Exists(Dir)) {
			return;
		}
		// 剛寫完的檔案可能還在被作業系統釋放；重試幾次，刪不掉也只是留下一個臨時目錄。
		for (var i = 0; i < 3; i++) {
			try {
				Directory.Delete(Dir, recursive: true);
				return;
			}
			catch (IOException) {
				Thread.Sleep(50);
			}
			catch (UnauthorizedAccessException) {
				Thread.Sleep(50);
			}
		}
	}
}
