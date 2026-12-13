namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
一個待處理的請求。

*為何要打包而不是把參數一個一個傳*: 方法處理器的簽名若隨參數增減而變,
路由表與每個處理器都要跟著改; 打包成一個上下文, 之後要加欄位(例如客戶端能力)
只需改這裡。
""")]
public class AcpCall {
	[Doc("請求 id 的原樣克隆; 回應時原樣抄回。")]
	public JsonElement Id { get; set; }

	[Doc("請求參數的原樣克隆; 沒有參數時為 null。")]
	public JsonElement? Params { get; set; }

	[Doc("協議出口; 只有 `session/prompt` 會用到(發 `session/update`)。")]
	public IAcpOut Out { get; set; } = null!;
}

[Doc("""
方法處理器的型別: 吃一次調用與取消令牌, 回一個結果。

*為何回傳結果而不是自己寫回應*: 寫回應要處理 id 抄回、錯誤外殼、
連線已斷等雜事; 集中在呼叫方做, 每個處理器就只關心自己的業務。
""")]
public delegate Task<AcpMethodRtn> FnAcpMethod(AcpCall Call, CT Ct);
