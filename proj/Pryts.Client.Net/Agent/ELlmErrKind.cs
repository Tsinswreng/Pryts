namespace Pryts.Client.Net.Agent;

using Tsinswreng.CsCore;

[Doc("""
接入層內部的失敗分類。

*為何是內部型別*: 對外契約只有 `LlmChunk` 的 `ErrMsg` 與 `Retryable`,
分類只在本層用來決定「是否重試」與「ErrMsg 前綴」; 放進契約層會讓供應商細節漏到上層。
""")]
internal enum ELlmErrKind{
	[Doc("服務端回了非 200。")]
	Http,
	[Doc("連線失敗或串流中途斷開。")]
	Network,
	[Doc("空閒超時。")]
	Timeout,
	[Doc("供應商以內容政策拒絕輸出。")]
	ContentRefused,
	[Doc("串流格式不合協議, 或響應不是 JSON。")]
	Protocol,
	[Doc("本地配置缺失或工具聲明不合法。")]
	Config,
}
