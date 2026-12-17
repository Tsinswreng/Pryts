namespace Pryts.Core;

using Tsinswreng.CsErr;
using K = Tsinswreng.CsErr.IErrNode;
using static Tsinswreng.CsErr.ErrNode;

[Doc($$"""
異常鍵族（CsErr 的 {{nameof(IErrNode)}}）。全項目拋錯一律拋這裡的鍵，不拋裸字符串。

*鍵不是文案*：鍵的用途是「可識別的失敗原因」，它會被：
1. 序列化成 {{nameof(ITypedErrView)}} 回給客戶端（只傳鍵與參數，不傳文案）；
2. 由客戶端用自己的譯文翻譯：`I18n.Get(Err.Type, ...)` 會以 `Error/` ＋ 錯誤路徑查文案（見 `I18nKeys`）。
故鍵的路徑一旦發佈就不該改——改了等於讓舊客戶端翻不出文案。

*命名約定*：成員名結尾的 `__` 是參數佔位符，`ToErr(參數...)` 會按順序填入。
`Mk` 造出的鍵**不帶任何標籤**——這正是默認語義：公開可見的業務異常（可示予用戶、由前端翻文案）。
只有「不可示人」的少數情況才自己加 `AppErrTags.Private`（或 `AppErrTags.SysErr`）。
""")]
public static class KeysErr {
	[Doc($$"""
	根節點。值來自 {{nameof(ErrRoot)}}，此處只是給調用方一個好記的名字。
	""")]
	public static K _Root = ErrRoot.Node;

	[Doc("此組的根節點；子鍵都以它為父。")]
	public static class Common {
		public static K _R = Mk(ErrRoot.Node, [nameof(Common)]);

		[Doc($$"""
		參數不合法。佔位符填字段名。
		#Eg[`throw {nameof(ArgErr__)}.ToErr(nameof(ReqLogin.Identity))`]
		""")]
		public static K ArgErr__ = Mk(_R, [nameof(ArgErr__)]);

		[Doc("未預期的失敗。回應給用戶時只說「請稍後重試」，詳細原因看服務端日誌。")]
		public static K UnknownErr = Mk(_R, [nameof(UnknownErr)]);

		[Doc("網絡不通或服務端不可達。客戶端把 HttpRequestException 之類的底層失敗歸到這裡。")]
		public static K NetWorkErr = Mk(_R, [nameof(NetWorkErr)]);
	}

	[Doc("用戶與認證相關。")]
	public static class User {
		[Doc("本組的根節點。")]
		public static K _R = Mk(ErrRoot.Node, [nameof(User)]);

		[Doc("登錄名已被佔用。")]
		public static K UniqNameTaken = Mk(_R, [nameof(UniqNameTaken)]);

		[Doc("郵箱已被佔用。")]
		public static K EmailTaken = Mk(_R, [nameof(EmailTaken)]);

		[Doc($$"""
		身份或密碼不正確。
		*刻意不區分「用戶不存在」與「密碼錯誤」*：分開會讓攻擊者能枚舉出哪些賬號存在。
		""")]
		public static K PasswordNotMatch = Mk(_R, [nameof(PasswordNotMatch)]);

		[Doc("請求未攜帶令牌，或令牌格式不合法。")]
		public static K NotLogin = Mk(_R, [nameof(NotLogin)]);

		[Doc("令牌已過期或被撤銷。客戶端應引導重新登錄。")]
		public static K TokenExpired = Mk(_R, [nameof(TokenExpired)]);
	}

	[Doc($$"""
	轡引擎與會話域的錯誤鍵（審查需-4 遷移）。

	*與 {{nameof(Pryts.Core.Agent.AgentMsgs)}} 的分工*: 鍵是跨端的機器契約（路徑＋參數），
	文案常量只是人讀的訊息來源；兩者由 {{nameof(Pryts.Core.Agent.AgentErr)}} 的工廠組裝到同一條例外上。
	*佔位符*: 成員名結尾的 `__` 是參數位置，`ToErr(參數...)` 依序填入
	（如 `SessNotFound__.ToErr(SessId)` → `Agent/SessNotFound[SessId]`）。
	""")]
	public static class Agent {
		[Doc("本組的根節點。")]
		public static K _R = Mk(ErrRoot.Node, [nameof(Agent)]);

		[Doc("會話不存在。佔位符填會話 id。")]
		public static K SessNotFound__ = Mk(_R, [nameof(SessNotFound__)]);

		[Doc("會話 id 為空或空白。")]
		public static K EmptySessId__ = Mk(_R, [nameof(EmptySessId__)]);

		[Doc("提示既沒有文字也沒有圖片。")]
		public static K EmptyPrompt__ = Mk(_R, [nameof(EmptyPrompt__)]);

		[Doc("指定的事件在會話日誌裡找不到。佔位符填事件 id。")]
		public static K EvNotFound__ = Mk(_R, [nameof(EvNotFound__)]);

		[Doc("改寫日誌時事件 id 為空或空白。")]
		public static K EmptyEvId__ = Mk(_R, [nameof(EmptyEvId__)]);

		[Doc("改寫日誌時指定的目標事件不是一輪的 TurnStart。佔位符填事件 id。")]
		public static K NotTurnStart__ = Mk(_R, [nameof(NotTurnStart__)]);

		[Doc("同一會話已有一輪正在進行。佔位符填會話 id。")]
		public static K TurnBusy__ = Mk(_R, [nameof(TurnBusy__)]);

		[Doc("取消後等這一輪收尾，時限內沒有等到。佔位符填會話 id。")]
		public static K TurnStillRunning__ = Mk(_R, [nameof(TurnStillRunning__)]);

		[Doc("複製會話事件（fork）時序列化失敗。佔位符填事件 id。")]
		public static K CopyEvFail__ = Mk(_R, [nameof(CopyEvFail__)]);

		[Doc("三層回退（單輪覆蓋→會話→全域）都沒有可用的模型名。")]
		public static K NoModel__ = Mk(_R, [nameof(NoModel__)]);

		[Doc($$"""
		選定的模型不支援圖片輸入，本輪卻帶了圖片。
		佔位符填模型名。能力來源見 {{nameof(Pryts.Core.Agent.IModelCapSrc)}}；未接來源時引擎不會做這個校驗。
		""")
		]
		public static K ModelNoImages__ = Mk(_R, [nameof(ModelNoImages__)]);
	}

	[Doc($$"""
	會話存儲域的錯誤鍵（SvcSessionStore 的 throw 遷移用）。

	*與 Agent 組的分工*: 「會話不存在／id 為空」是引擎與存儲共用的失敗概念，
	存儲側直接引用 {{nameof(Agent)}}.SessNotFound__／EmptySessId__，不另立重複鍵；
	本組只放存儲層特有的失敗（建立撞 id、附件內容不合法等）。
	""")]
	public static class Session {
		[Doc("本組的根節點。")]
		public static K _R = Mk(ErrRoot.Node, [nameof(Session)]);

		[Doc("以既存的 id 建立會話（撞 id）。佔位符填會話 id。")]
		public static K SessExists__ = Mk(_R, [nameof(SessExists__)]);

		[Doc("附件引用的相對路徑越出會話附件目錄（路徑攻擊防護攔下）。佔位符填相對路徑。")]
		public static K AttachPathEscape__ = Mk(_R, [nameof(AttachPathEscape__)]);

		[Doc("附件的 Base64 內容不合法，無法解碼成圖片。佔位符填原因或引用路徑。")]
		public static K BadBase64__ = Mk(_R, [nameof(BadBase64__)]);
	}
}

[Doc($$"""
錯誤鍵樹的根。**刻意獨立成一個類型**，而不是 {{nameof(KeysErr)}} 的成員。

*為何*：分組類（{{nameof(KeysErr)}}.Common 等）的鍵要以根為父。若根長在外層 {{nameof(KeysErr)}} 上，
分組類初始化時讀根就會觸發 {{nameof(KeysErr)}} 初始化，而外層類初始化又要碰分組成員——
此時分組類**正在**初始化中，CLR 不允許重入，成員仍是 null。
根搬到獨立類型後，兩邊互不牽扯。
""")]
internal static class ErrRoot {
	[Doc("根鍵，路徑 `Error`。")]
	public static K Node = Mk(null, ["Error"]);
}





