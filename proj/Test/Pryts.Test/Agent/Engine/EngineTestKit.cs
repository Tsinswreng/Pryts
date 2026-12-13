namespace Pryts.Test.Agent.Engine;

using Pryts.Core.Agent;
using Tsinswreng.CsCore;

[Doc("引擎用例的裝配工具：目錄、服務與清理。")]
public static partial class EngineTestKit {
	[Doc($$"""
	裝一套完整的引擎環境。
	#Prm[{{nameof(MaxSteps)}}][步數上限。]
	#Prm[{{nameof(CompactThreshold)}}][壓縮閾值（估算 token）。]
	#Prm[{{nameof(Perm)}}][權限模式。]
	""")]
	public static partial EngineEnv MkEnv(
		i32 MaxSteps = 8,
		i32 CompactThreshold = 60000,
		EPermMode Perm = EPermMode.Full
	);

	[Doc("造一個本進程專用、不會與其他用例撞名的臨時目錄。")]
	public static partial str MkTmpDir();

	[Doc("盡力刪掉臨時目錄；檔案被短暫占用時重試幾次，最終失敗也不讓用例失敗。")]
	public static partial void TryDelete(str Dir);

	[Doc("把一個會話的全部事件讀成清單；用例斷言事件序列用。")]
	public static partial Task<IList<Pryts.Core.Session.SessEv>> ReadAll(
		Pryts.Core.Session.ISessionStore Store, str SessId
	);

	[Doc("把事件序列壓成「種類,種類,…」的字串，失敗訊息裡一眼看得出實際順序。")]
	public static partial str TypeSeq(IList<Pryts.Core.Session.SessEv> Evs);

	[Doc("造一個正文增量片段。")]
	public static partial Pryts.Core.Llm.LlmChunk ChunkText(str Text);

	[Doc("造一個思考增量片段。")]
	public static partial Pryts.Core.Llm.LlmChunk ChunkThinking(str Text);

	[Doc("造一個工具調用參數增量片段；Id／Name 通常只在該調用的首片帶。")]
	public static partial Pryts.Core.Llm.LlmChunk ChunkTool(
		i32 Index, str? Id, str? Name, str? ArgsDelta
	);

	[Doc("造一個用量片段。")]
	public static partial Pryts.Core.Llm.LlmChunk ChunkUsage(
		i64 In, i64 Out, i64? Cache
	);

	[Doc("造一個正常結束片段。")]
	public static partial Pryts.Core.Llm.LlmChunk ChunkDone(str? StopReason);

	[Doc("造一個失敗結束片段。")]
	public static partial Pryts.Core.Llm.LlmChunk ChunkError(str ErrMsg);
}
