namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Tsinswreng.CsCore;

[Doc("""
系統提示與模型歷史的組裝。

*可分開測*: 提示詞質量是這個產品的主要競爭力, 把它做成獨立介面, 才能單獨替換與測試。
""")]
public interface IPromptBuilder{
	[Doc("組裝系統提示: 基礎指令、環境事實、說明檔、工具清單、技能清單。")]
	Task<str> BuildSystem(str SessId, str Cwd, CT Ct);

	[Doc("由會話日誌投影出模型歷史。壓縮摘要也在其中。")]
	Task<IList<LlmMsg>> BuildHistory(str SessId, CT Ct);
}

[Doc("""
上下文壓縮。

*何時壓*: 由實現按 token 估算與閾值判斷; 呼叫方只問「要不要壓」與「壓完沒有」。
""")]
public interface ICompactor{
	[Doc("判斷是否需要壓縮並執行; 真的壓了回 true。")]
	Task<bool> MaybeCompact(str SessId, CT Ct);

	[Doc("""
	無視閾值, 立即壓縮一次。
	*用途*: 使用者主動下 `/compact` 這類命令時要立刻見效, 不能等閾值。
	#Rtn[真的壓了回 true; 歷史太短無可壓時回 false。]
	""")]
	Task<bool> ForceCompact(str SessId, CT Ct);
}
