namespace Pryts.Client.Net.Agent;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Llm;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
OpenAI 兼容協議的模型接入器。首個供應商是 DeepSeek。

*為何叫 OpenAi 而不是 DeepSeek*: DeepSeek 走的就是 OpenAI 兼容協議, 請求體與串流格式相同;
本類只認協議, 換一家兼容供應商時只要改配置, 不必改代碼。

*串流形態*: POST `{ApiBaseUrl}/chat/completions`, `stream=true`, 逐條 SSE 事件映射成
{{nameof(LlmChunk)}}; 正常結束發一條 {{nameof(ELlmChunk.Done)}}, 失敗發一條
{{nameof(ELlmChunk.Error)}} 後結束。

*取消*: 取消時拋 {{nameof(OperationCanceledException)}} 而不吐 cancelled 的 Done——
CT 貫穿整個鏈路是 .NET 的慣例; 已收到的部分內容由呼叫方自行處置。

*重試*: 只重試「還沒吐出任何片段」的失敗(限流、5xx、連線、超時), 最多
{{nameof(OptLlmOpenAi.MaxRetries)}} 次並指數退避; 吐過片段一律不重試, 免得介面上出現重複內容。
""")]
public partial class SvcLlmOpenAi : ILLM, IDisposable{
	[Doc("串流路徑。協議定死, 不隨供應商變。")]
	private const str ChatCompletionsPath = "/chat/completions";

	[Doc($$"""
	配置讀者。位址、金鑰、模型名按 {{nameof(KeysAppCfg)}} 的三個鍵取。

	*為何是讀者而不是直接讀 `AppCfg.Inst`*: 鍵族在 `Pryts.Client`, 配置門面在
	`Pryts.Biz.LocalClient`, 而本程序集只該依賴契約層; 注入 {{nameof(ICfgReader)}} 之後,
	實現與「配置從哪個檔案來」解耦, 測試也不必碰檔案系統。
	""")]
	public ICfgReader Cfg {get;set;}

	[Doc("重試與超時策略; 與協議無關, 故獨立成選項。")]
	public OptLlmOpenAi Opt {get;set;} = new();

	[Doc("共用的 HttpClient。HttpClient 設計成可重用, 每次 new 會耗盡通訊埠; 測試時換成帶假 handler 的實例。")]
	public HttpClient Http {get;set;}

	[Doc($$"""
	建立接入器。
	#Prm[{{nameof(Cfg)}}][配置讀者。]
	""")]
	public partial SvcLlmOpenAi(ICfgReader Cfg);

	[Doc($$"""
	建立接入器, 並用指定的 HTTP 處理器發請求。
	#Prm[{{nameof(Cfg)}}][配置讀者。]
	#Prm[{{nameof(Handler)}}][HTTP 處理器; 測試用假處理器回放串流。]
	""")]
	public partial SvcLlmOpenAi(ICfgReader Cfg, HttpMessageHandler Handler);

	[Doc($$"""
	發一次請求並按到達順序吐片段, 以 Done 或 Error 結束; 取消時拋 {{nameof(OperationCanceledException)}}。
	#Prm[{{nameof(Req)}}][請求內容。]
	#Prm[{{nameof(Ct)}}][取消。]
	""")]
	public partial IAsyncEnumerable<LlmChunk> Stream(LlmReq Req, CT Ct);

	[Doc("釋放內部建立的 HttpClient。")]
	public partial void Dispose();

	[Doc($$"""
	把請求與配置解析成一次請求實際使用的參數。
	#Prm[{{nameof(Req)}}][請求; 其中 {{nameof(LlmReq.Model)}} 為空時取配置的預設模型。]
	#Rtn[位址、金鑰、模型三項。]
	""")]
	private partial LlmOpenAiCfg ResolveCfg(LlmReq Req);

	[Doc($$"""
	一次嘗試的原始串流。失敗一律以 {{nameof(LlmCallErr)}} 拋出, 由 {{nameof(Stream)}} 分類、重試或轉成 Error 片段。
	#Prm[{{nameof(Req)}}][請求內容。]
	#Prm[{{nameof(Cfg)}}][已解析的接入參數。]
	#Prm[{{nameof(Ct)}}][取消。]
	""")]
	private partial IAsyncEnumerable<LlmChunk> StreamOnce(LlmReq Req, LlmOpenAiCfg Cfg, CT Ct);

	[Doc("建立一次 HTTP 請求。HttpRequestMessage 不能重複送出, 故每次嘗試都新建。")]
	private partial HttpRequestMessage MkHttpReq(str Body, LlmOpenAiCfg Cfg);

	[Doc("讀出錯誤響應體; 讀不出來時回空串, 免得掩蓋原本的 HTTP 錯誤。")]
	private static partial Task<str> ReadBodyAsync(HttpContent Content, CT Ct);

	[Doc("把非 200 的響應分類成接入錯誤。")]
	private static partial LlmCallErr MkHttpErr(i32 Status, str Body);

	[Doc("重試前的指數退避等待。第 n 次重試等 Base * 2^(n-1), 以 RetryMaxDelay 為上限。")]
	private static partial Task DelayBackoff(i32 Attempt, OptLlmOpenAi Opt, CT Ct);

	[Doc("配置項缺失時直接給出的 Error 片段; 這種失敗重試多少次都一樣, 標為不可重試。")]
	private static partial LlmChunk MkCfgErrChunk(str KeyName);
}
