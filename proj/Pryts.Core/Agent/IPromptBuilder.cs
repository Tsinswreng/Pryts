namespace Pryts.Core.Agent;

using Pryts.Core.Llm;
using Pryts.Core.Session;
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

[Doc($$"""
系統提示裡「每步都會變」的行的前綴（審查工-2）。

*為何定義在契約層*: 引擎（Core）按這些前綴生成系統提示的去重鍵, 組裝端（Biz 的
SvcPromptBuilder）按它們寫出環境事實段。前綴寫死在兩處時, 改一端措辭另一端立刻靜默失效
（SystemPrompt 事件每步一條、日誌暴增, 且無編譯期信號）。收斂到這裡, 兩端引用同一份常量。
*維護紀律*: 組裝端新增「易變行」時必須同步加前綴到這裡。
""")]
public static class SysPromptVolatileLines {
	[Doc("""
	易變行的前綴清單（Ordinal 比較）。
	目前含環境事實段的「當前時間：」與「Unix 毫秒：」兩行。
	""")]
	public static readonly IList<str> Prefixes = [
		"當前時間：",
		"Unix 毫秒：",
	];
}

[Doc("""
上下文壓縮。

*何時壓*: 由實現按 token 估算與閾值判斷; 呼叫方只問「要不要壓」與「壓完沒有」。
""")]
public interface ICompactor{
	[Doc("判斷是否需要壓縮並執行; 真的壓了回 true。")]
	Task<bool> MaybeCompact(str SessId, CT Ct);

	[Doc($$"""
	{{nameof(MaybeCompact)}} 的事件版（審查擴-1／效-6, 照漸近重構法新增）。

	*與 {{nameof(MaybeCompact)}} 的差別*: 回傳剛追加的 {{nameof(ESessEvType.Compact)}}
	事件本身（沒壓回 null）, 引擎拿著它即可廣播與通知, 不必回讀全量日誌只爲找最後一條。
	事件由壓縮器落地（它本來就要寫）, 廣播仍屬引擎——「誰寫誰不廣播」的分工不變。
	*默認實現*: 舊實現退回 bool 契約（不提供事件）; 引擎側對 null 會保守地回讀一次最後一條。
	""")]
	Task<SessEv?> MaybeCompactEv(str SessId, CT Ct) {
		return EvFallback(this, SessId, Ct);
	}

	[Doc("默認實現的輔助: 跑舊契約並以 null 回報（舊壓縮器給不出事件實體）。")]
	static async Task<SessEv?> EvFallback(ICompactor z, str SessId, CT Ct) {
		await z.MaybeCompact(SessId, Ct);
		return null;
	}

	[Doc("""
	無視閾值, 立即壓縮一次。
	*用途*: 使用者主動下 `/compact` 這類命令時要立刻見效, 不能等閾值。
	#Rtn[真的壓了回 true; 歷史太短無可壓時回 false。]
	""")]
	Task<bool> ForceCompact(str SessId, CT Ct);
}
