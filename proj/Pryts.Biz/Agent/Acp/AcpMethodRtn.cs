namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
一個方法的處理結果: 要嘛是一段 result JSON, 要嘛是一個錯誤。

*為何不拋例外*: 方法層的錯誤(參數不對、會話不存在)在協議上是正常的回應,
不是程式缺陷; 用回傳值表達, 才不會把「客戶端打了錯的 sessionId」記成內部錯誤。
真正的程式缺陷仍會拋出, 由呼叫方轉成 -32603。
""")]
public partial class AcpMethodRtn {
	[Doc("成功時的 result 物件 JSON; 失敗時為 null。")]
	public str? ResultJson { get; set; }
	[Doc("失敗時的錯誤碼; 成功時為 0。")]
	public i32 ErrCode { get; set; }
	[Doc("失敗時給客戶端的原因; 成功時為 null。")]
	public str? ErrMsg { get; set; }
	[Doc("失敗時可選的附加資料(物件 JSON); 沒有就 null。")]
	public str? ErrDataJson { get; set; }

	[Doc("是否為失敗; 以 {{nameof(ErrMsg)}} 有值為準。")]
	public bool IsErr => ErrMsg is not null;

	[Doc("""
	造一個成功結果。

	#Prm[ResultJson][result 物件 JSON; 預設空物件]
	#Rtn[成功結果]
	""")]
	public static partial AcpMethodRtn Ok(str ResultJson = "{}");

	[Doc("""
	造一個失敗結果。

	#Prm[Code][標準錯誤碼, 見 {{nameof(AcpErrCode)}}]
	#Prm[Msg][給客戶端的原因, 英文一句話]
	#Prm[DataJson][可選的附加資料]
	#Rtn[失敗結果]
	""")]
	public static partial AcpMethodRtn Err(i32 Code, str Msg, str? DataJson = null);

	[Doc("""
	造一個「參數不合法」的失敗結果。

	*為何要這個便捷方法*: 參數錯誤是最常見的一類, 每個處理器都寫一次
	`Err({{nameof(AcpErrCode.InvalidParams)}}, …)` 只是噪音。

	#Prm[Msg][說明哪個參數怎麼了]
	#Rtn[失敗結果]
	""")]
	public static partial AcpMethodRtn BadParams(str Msg);
}
