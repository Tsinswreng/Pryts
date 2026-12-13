namespace Pryts.Client.Net.Agent;

using Pryts.Core.Llm;
using Tsinswreng.CsCore;

[Doc("""
接入層內部的失敗。

*為何用例外而不是直接回片段*: 失敗可能發生在串流的任何一次讀取裡,
而 `yield return` 不能出現在帶 `catch` 的 `try` 中; 先以例外拋出、由最外層統一轉成
{{nameof(LlmChunk)}} 的 Error 片段, 分類與重試的邏輯就只寫一遍。
*不出本層*: 這是內部型別, 呼叫方只看得到 Error 片段。
""")]
internal sealed partial class LlmCallErr : Exception{
	[Doc("失敗分類; 決定 `Retryable` 與 ErrMsg 前綴。")]
	public ELlmErrKind Kind {get;}

	[Doc("是否值得重試(限流、5xx、連線、超時)。")]
	public bool Retryable {get;}

	[Doc("HTTP 狀態碼; 不是 HTTP 失敗時為 null。")]
	public i32? HttpStatus {get;}

	[Doc($$"""
	建立一次接入失敗。
	#Prm[{{nameof(Kind)}}][失敗分類。]
	#Prm[{{nameof(Retryable)}}][是否值得重試。]
	#Prm[{{nameof(Msg)}}][人類可讀的原因; 會成為 ErrMsg 的主體。]
	#Prm[{{nameof(HttpStatus)}}][HTTP 狀態碼; 非 HTTP 失敗給 null。]
	#Prm[{{nameof(Inner)}}][底層例外; 沒有就給 null。]
	""")]
	public partial LlmCallErr(
		ELlmErrKind Kind
		,bool Retryable
		,str Msg
		,i32? HttpStatus = null
		,Exception? Inner = null
	);

	[Doc($$"""
	轉成串流的 Error 片段。
	#Rtn[種類為 {{nameof(ELlmChunk.Error)}} 的片段, 帶 ErrMsg 與 Retryable。]
	""")]
	public partial LlmChunk ToChunk();

	[Doc("分類的穩定前綴; 進日誌與 ErrMsg, 只用英文小寫與下劃線。")]
	private static partial str KindTag(ELlmErrKind Kind);
}
