//Impl: 聲明見 LlmCallErr.cs。
namespace Pryts.Client.Net.Agent;

using Pryts.Core.Llm;

internal sealed partial class LlmCallErr{
	public partial LlmCallErr(
		ELlmErrKind Kind
		,bool Retryable
		,str Msg
		,i32? HttpStatus
		,Exception? Inner
	) : base($"[{KindTag(Kind)}] {Msg}", Inner) {
		this.Kind = Kind;
		this.Retryable = Retryable;
		this.HttpStatus = HttpStatus;
	}

	public partial LlmChunk ToChunk(){
		return new LlmChunk{
			Kind = ELlmChunk.Error,
			ErrMsg = Message,
			Retryable = Retryable,
		};
	}

	private static partial str KindTag(ELlmErrKind Kind){
		switch(Kind){
			case ELlmErrKind.Http:
				return "http";
			case ELlmErrKind.Network:
				return "network";
			case ELlmErrKind.Timeout:
				return "timeout";
			case ELlmErrKind.ContentRefused:
				return "content_refused";
			case ELlmErrKind.Protocol:
				return "protocol";
			case ELlmErrKind.Config:
				return "config";
			default:
				return "error";
		}
	}
}
