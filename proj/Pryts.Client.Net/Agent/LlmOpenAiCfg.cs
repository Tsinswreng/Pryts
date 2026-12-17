namespace Pryts.Client.Net.Agent;

using Tsinswreng.CsCore;

[Doc("""
一次請求實際使用的接入參數。

*為何要有這層快照*: 配置可在執行中改變; 一次請求從組裝到串流結束要用同一份值,
中途改配置不該讓同一條請求的位址與模型名各變一半。
""")]
public class LlmOpenAiCfg{
	[Doc("接口基地址, 結尾不含斜線。請求路徑固定接 `/chat/completions`。")]
	public str ApiBaseUrl {get;set;} = "";

	[Doc("API 金鑰; 放進 `Authorization: Bearer`。")]
	public str ApiKey {get;set;} = "";

	[Doc("模型名。請求自己指定時用請求的, 否則取配置的預設模型。")]
	public str Model {get;set;} = "";

	[Doc("""
	此模型是否支援思考欄位(`reasoning_content`)的回寫。

	*為何要快照在這層*: 能力屬於「這一次請求用的那個模型」;
	由 {{nameof(SvcLlmOpenAi)}} 的配置解析按模型清單填入,
	wire 層只看快照, 不再回頭查配置——同一條請求內語義穩定。
	""")]
	public bool SupportsThinking {get;set;}
}
