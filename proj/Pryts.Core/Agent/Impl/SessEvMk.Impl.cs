namespace Pryts.Core.Session;

using Pryts.Core.Agent;
using Pryts.Core.Infra.Json;
using Pryts.Core.Llm;
using Pryts.Core.Tools;
using Tsinswreng.CsTempus;

// 實現文件：只放 SessEvMk 各工廠的實現，聲明見 SessEvMk.cs。

public static partial class SessEvMk {

	public static partial str NewId() {
		// ULID 前 48 位是毫秒時間戳，故同一毫秒內的事件仍可按生成順序排序。
		return Ulid.NewUlid().ToString();
	}

	public static partial SessEv Mk(ESessEvType Type) {
		// 時間戳由工廠統一填：呼叫方漏填 Ts 會讓日誌排序與「最近活動」全部失真。
		return new SessEv {
			Id = NewId(),
			Ts = UnixMs.Now(),
			Type = Type,
		};
	}

	public static partial SessEv TurnStart() {
		return Mk(ESessEvType.TurnStart);
	}

	public static partial SessEv TurnEnd(str StopReason) {
		var R = Mk(ESessEvType.TurnEnd);
		R.StopReason = StopReason;
		return R;
	}

	public static partial SessEv UserMsg(str? Text) {
		var R = Mk(ESessEvType.UserMsg);
		R.Text = Text;
		return R;
	}

	public static partial SessEv AssistantMsg(str? Text, str? Thinking, str? Model) {
		var R = Mk(ESessEvType.AssistantMsg);
		R.Text = Text;
		R.Thinking = Thinking;
		R.Model = Model;
		return R;
	}

	public static partial SessEv ToolCallEv(ToolCall Call) {
		var R = Mk(ESessEvType.ToolCall);
		R.ToolCallId = Call.Id;
		R.ToolName = Call.Name;
		// 參數照原樣落盤：模型給的 JSON 可能不合法，投影與錯誤回填都要看到原樣。
		R.ArgsJson = Call.ArgsJson;
		return R;
	}

	public static partial SessEv ToolResultEv(ToolCall Call, ToolOut Out) {
		var R = Mk(ESessEvType.ToolResult);
		R.ToolCallId = Call.Id;
		R.ToolName = Call.Name;
		R.Result = Out.Content;
		R.IsError = Out.IsError;
		return R;
	}

	public static partial SessEv UsageEv(str? Model, i64? InTokens, i64? OutTokens, i64? CacheHitTokens) {
		var R = Mk(ESessEvType.Usage);
		R.Model = Model;
		R.InTokens = InTokens;
		R.OutTokens = OutTokens;
		R.CacheHitTokens = CacheHitTokens;
		return R;
	}

	public static partial SessEv CompactEv(str Summary) {
		var R = Mk(ESessEvType.Compact);
		R.Text = Summary;
		return R;
	}

	public static partial SessEv SystemPromptEv(str Text) {
		var R = Mk(ESessEvType.SystemPrompt);
		R.Text = Text;
		return R;
	}

	public static partial SessEv ErrEv(str ErrMsg, str? PartialText = null) {
		var R = Mk(ESessEvType.Err);
		R.ErrMsg = ErrMsg;
		// 取消時把已產生的正文一併留下：界面要能顯示「生成到一半就停了」。
		// 投影端不把 Err 當模型歷史，故這些文字不會被送回模型。
		R.Text = PartialText;
		return R;
	}

	public static partial SessEv SessMetaEv(SessMeta Meta) {
		var R = Mk(ESessEvType.SessMeta);
		// 中繼資料本身有多個欄位，事件型別卻只有扁平欄位；
		// 用既有 ArgsJson 裝整份 JSON 比在事件上再長出六七個專用欄位更省。
		R.ArgsJson = AppJson.Inst.Serialize(Meta, AppJsonCtx.Default.SessMeta);
		R.Text = Meta.Title;
		return R;
	}

	public static partial SessEv CfgChangeEv(EPermMode? PermMode, str? Model, str? Cwd) {
		var R = Mk(ESessEvType.CfgChange);
		// 權限模式是枚舉，事件沒有對應欄位，故以文字存；
		// 讀端用 Enum.TryParse 還原，格式由本工廠與投影端約定。
		R.Text = PermMode?.ToString();
		R.Model = Model;
		// 工作目錄有專屬欄位; 沒改時留 null, 序列化端會省略。
		R.Cwd = Cwd;
		return R;
	}

	public static partial SessEv SubagentEv(str ChildId, str State, str Summary) {
		var R = Mk(ESessEvType.Subagent);
		R.SubagentId = ChildId;
		R.SubagentState = State;
		// 摘要放 Text: 界面對 Subagent 事件的顯示分支讀它, 不必另解結構。
		R.Text = Summary;
		return R;
	}
}
