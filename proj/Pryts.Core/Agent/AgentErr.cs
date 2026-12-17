namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;
using Tsinswreng.CsErr;

[Doc($$"""
引擎域錯誤的兩個例外載體：攜帶 {{nameof(KeysErr.Agent)}} 的鍵與參數，同時保留 BCL 例外型別的語義。

*為何不直接拋 {{nameof(TypedErr)}}（即 `KeysErr.Agent.Xxx.ToErr()`）*：
{{nameof(TypedErr)}} 的 Message 是空的（CsErr 只傳鍵＋參數，文案由接收端翻譯），
而本專案的消費端還沒有「按鍵翻文案」的鏈路——界面顯示 `Ex.Message`、
ACP 按例外型別映射錯誤碼（{{nameof(ArgumentException)}} → -32602）、引擎自己也把
`Ex.Message` 寫進 Err 事件。直接換成空 Message 的 {{nameof(TypedErr)}} 會讓這三處都拿到空字串。
*這兩個型別的取捨*: 實作 {{nameof(ITypedErr)}}（鍵＋參數＋標籤齊全，序列化與日後按鍵翻譯不受影響），
同時分別繼承 {{nameof(ArgumentException)}}／{{nameof(InvalidOperationException)}}，
讓既有的型別 catch（測試與 ACP）與人讀 Message 兩條路都保住。
等客戶端接上按鍵翻譯後，可以再評估是否收斂回裸 {{nameof(TypedErr)}}。
""")]
public class AgentArgErr : ArgumentException, ITypedErr {
	[Doc("錯誤鍵；來自 KeysErr.Agent。")]
	public IErrNode Type { get; set; } = null!;

	[Doc("模板參數；與鍵名裡的 `__` 佔位符一一對應。")]
	public IList<obj?>? Args { get; set; }

	[Doc("調試資訊；只進日誌，不過線。")]
	public IList<obj?>? DebugInfo { get; set; }

	[Doc("錯誤全路徑鍵，例如 `Agent/SessNotFound`。")]
	public str Key {
		get {
			return Type?.ToString() ?? "";
		}
	}

	[Doc("鍵路徑的分隔符；跟隨錯誤鍵。")]
	public str? PathSep {
		get {
			return Type?.PathSep;
		}
	}

	[Doc("分類標籤；跟隨錯誤鍵。")]
	public ISet<str>? Tags {
		get {
			return Type?.Tags;
		}
	}

	[Doc("作者認可示人的技術說明；默認 null＝不傳。")]
	public IList<str>? Details { get; set; }

	[Doc("附帶的錯誤容器；與 TypedErr 同構。")]
	public IList<obj?> Errors { get; set; } = [];

	[Doc("以文案與錯誤鍵建構。")]
	public AgentArgErr(str Message, IErrNode Type, IList<obj?>? Args) : base(Message) {
		this.Type = Type;
		this.Args = Args;
	}
}

[Doc($$"""
狀態衝突類的引擎錯誤（重入、仍在執行、沒有模型）。
分類與取捨見 {{nameof(AgentArgErr)}}；這裡保留 {{nameof(InvalidOperationException)}} 的型別語義。
""")]
public class AgentStateErr : InvalidOperationException, ITypedErr {
	[Doc("錯誤鍵；來自 KeysErr.Agent。")]
	public IErrNode Type { get; set; } = null!;

	[Doc("模板參數；與鍵名裡的 `__` 佔位符一一對應。")]
	public IList<obj?>? Args { get; set; }

	[Doc("調試資訊；只進日誌，不過線。")]
	public IList<obj?>? DebugInfo { get; set; }

	[Doc("錯誤全路徑鍵，例如 `Agent/TurnBusy`。")]
	public str Key {
		get {
			return Type?.ToString() ?? "";
		}
	}

	[Doc("鍵路徑的分隔符；跟隨錯誤鍵。")]
	public str? PathSep {
		get {
			return Type?.PathSep;
		}
	}

	[Doc("分類標籤；跟隨錯誤鍵。")]
	public ISet<str>? Tags {
		get {
			return Type?.Tags;
		}
	}

	[Doc("作者認可示人的技術說明；默認 null＝不傳。")]
	public IList<str>? Details { get; set; }

	[Doc("附帶的錯誤容器；與 TypedErr 同構。")]
	public IList<obj?> Errors { get; set; } = [];

	[Doc("以文案與錯誤鍵建構。")]
	public AgentStateErr(str Message, IErrNode Type, IList<obj?>? Args) : base(Message) {
		this.Type = Type;
		this.Args = Args;
	}
}

[Doc($$"""
引擎域錯誤的工廠：把「鍵（機器契約）＋文案（人讀）＋參數」組裝成一條例外。

*分工*: 鍵來自 {{nameof(KeysErr)}}.Agent，文案來自 {{nameof(AgentMsgs)}}（{{nameof(IAgentSvc)}} 契約層），
參數依序填入鍵名的 `__` 佔位符。呼叫端一行搞定，不必每處都手拼三樣東西。
""")]
public static class AgentErr {
	[Doc($$"""
	造一條「呼叫方給錯參數」類的引擎錯誤。
	#Eg[`throw {nameof(AgentErr)}.Arg({nameof(KeysErr)}.Agent.SessNotFound__, {nameof(AgentMsgs)}.SessNotFound, SessId)`]
	""")]
	public static AgentArgErr Arg(IErrNode Key, str Text, params obj?[] Args) {
		return new AgentArgErr(Text, Key, Args);
	}

	[Doc("造一條「狀態衝突」類的引擎錯誤（重入、仍在執行、沒有模型）。")]
	public static AgentStateErr State(IErrNode Key, str Text, params obj?[] Args) {
		return new AgentStateErr(Text, Key, Args);
	}
}
