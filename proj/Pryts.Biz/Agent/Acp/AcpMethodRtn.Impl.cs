namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("{{nameof(AcpMethodRtn)}} 的實現。")]
public partial class AcpMethodRtn {
	public static partial AcpMethodRtn Ok(str ResultJson = "{}") {
		// 1: 成功只需要那段 result; 錯誤欄位保持預設, IsErr 自然是假。
		return new AcpMethodRtn { ResultJson = ResultJson };
	}

	public static partial AcpMethodRtn Err(i32 Code, str Msg, str? DataJson = null) {
		// 1: 錯誤一定帶碼與訊息; data 只在呼叫方有額外事實時才放。
		return new AcpMethodRtn { ErrCode = Code, ErrMsg = Msg, ErrDataJson = DataJson };
	}

	public static partial AcpMethodRtn BadParams(str Msg) {
		// 1: 參數類錯誤一律用同一個碼, 客戶端才能一致處理。
		return Err(AcpErrCode.InvalidParams, AcpTexts.ParamPrefix + Msg);
	}
}
