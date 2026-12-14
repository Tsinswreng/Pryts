namespace Pryts.Test.Agent.Web;

using Pryts.Biz.Agent.Web;
using Pryts.Test.Agent.Llm;
using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 `SvcWebFetch` 與 `ToolWebFetch`: 轉純文本、跟重定向、失敗分類與權限。

*全部離線*: 用假的 HTTP 處理器回放頁面, 不連真網路; 逾時與連線中斷靠假串流製造。
""")]
public partial class TestWebTools{
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterFetch();

	[Doc("HTML 要轉成純文本: 去掉 script／style, 保留段落, 連結展開成 `文字 (URL)`, 實體解碼。")]
	public partial Task<nil> Fetch_Html_ConvertsToText(obj? O);

	[Doc("302 要跟隨, 且回報最終位址與最終狀態碼。")]
	public partial Task<nil> Fetch_FollowsRedirect_FinalUrl(obj? O);

	[Doc("非 2xx 要以 HttpStatus 失敗。")]
	public partial Task<nil> Fetch_Non2xx_HttpStatus(obj? O);

	[Doc("二進位型別(例如 image/png)要以 NotText 失敗。")]
	public partial Task<nil> Fetch_NonText_NotText(obj? O);

	[Doc("`application/json` 屬於允許的型別, 且不得被當成 HTML 解析。")]
	public partial Task<nil> Fetch_Json_Allowed_RawText(obj? O);

	[Doc("缺 Content-Type 時仍以 NotText 失敗。")]
	public partial Task<nil> Fetch_MissingContentType_NotText(obj? O);

	[Doc("超過位元組上限要以 TooLarge 失敗, 且不把整份內容讀完。")]
	public partial Task<nil> Fetch_TooLarge_TooLarge(obj? O);

	[Doc("逾時要以 Timeout 失敗。")]
	public partial Task<nil> Fetch_Timeout_Timeout(obj? O);

	[Doc("DNS 解析失敗要以 Dns 分類。")]
	public partial Task<nil> Fetch_Dns_Dns(obj? O);

	[Doc("不是絕對 http／https 的位址要以 InvalidUrl 失敗。")]
	public partial Task<nil> Fetch_InvalidUrl(obj? O);

	[Doc("只讀模式下抓取照常放行(純讀取工具)。")]
	public partial Task<nil> Tool_ReadOnly_Allowed(obj? O);

	[Doc("缺 url 參數時要回工具錯誤, 而不是拋例外。")]
	public partial Task<nil> Tool_MissingUrl_ArgErr(obj? O);

	[Doc("未開 `WebAllowPrivate` 時, 私網／迴環位址要以 ForbiddenAddress 拒絕。")]
	public partial Task<nil> Fetch_PrivateAddress_Rejected(obj? O);

	[Doc("重定向的每一跳都要重新檢查: 公開位址 302 到私網也要被拒。")]
	public partial Task<nil> Fetch_RedirectToPrivate_Rejected(obj? O);

	[Doc("開 `WebAllowPrivate` 時私網位址要放行。")]
	public partial Task<nil> Fetch_PrivateAllowed_WhenConfigured(obj? O);

	[Doc("SSRF 位址判斷要涵蓋 IPv4 與 IPv6 的各段保留範圍。")]
	public partial Task<nil> Ssrf_IsBlockedAddress_Ranges(obj? O);

	[Doc("回應是 GBK 時要依 charset 正確解碼(需註冊 code page provider)。")]
	public partial Task<nil> Fetch_Gbk_Decoded(obj? O);

	[Doc("造一個接上假處理器的抓取器; 選項可覆蓋。")]
	private static partial SvcWebFetch MkSvc(
		FakeHttpHandler Handler, OptWeb? Opt = null, bool AllowPrivate = true
	);
}
