//Impl: 聲明見 McpErr.cs。
namespace Pryts.Biz.Agent.Mcp;

public sealed partial class McpErr{
	public partial McpErr(str Message, Exception? Inner) : base(Message, Inner){
	}

	public partial McpErr(i32 Code, str Message, Exception? Inner) : base($"{Message} (JSON-RPC error {Code})", Inner){
		this.Code = Code;
	}
}
