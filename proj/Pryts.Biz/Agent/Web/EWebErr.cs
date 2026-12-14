namespace Pryts.Biz.Agent.Web;

using Tsinswreng.CsCore;

[Doc("""
Web 工具可預期的失敗分類。

*只在本層用*：對外只回 {{nameof(Pryts.Core.Tools.ToolOut)}} 的文字；
分類的用途是讓同一個失敗在各個工具裡都給出同樣清楚的一句話。
""")]
public enum EWebErr{
	[Doc("網址不合法; 只接受絕對的 http／https 網址。")]
	InvalidUrl,
	[Doc("DNS 解析失敗。")]
	Dns,
	[Doc("逾時。")]
	Timeout,
	[Doc("回應不是 2xx。")]
	HttpStatus,
	[Doc("內容型別不是 text/html 或 text/plain。")]
	NotText,
	[Doc("內容超過大小上限。")]
	TooLarge,
	[Doc("其他連線失敗(連線被拒、TLS、連線中斷)。")]
	Network,
	[Doc("回應格式不合預期, 例如重定向缺 Location。")]
	Protocol,
	[Doc("目標是私網、迴環、連結本地或保留位址; 由 `WebAllowPrivate` 決定是否放行。")]
	ForbiddenAddress,
}
