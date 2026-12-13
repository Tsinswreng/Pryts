//Impl: 聲明見 McpToolName.cs。
namespace Pryts.Biz.Agent.Mcp;

using System.Text;

public static partial class McpToolName{
	public static partial str Mk(str Prefix, str Server, str Tool, i32 MaxLen){
		var Name = Sanitize(Prefix) + Sep + Sanitize(Server) + Sep + Sanitize(Tool);
		// 限制長度時保留前綴: 前綴是「這是 MCP 工具」的線索, 比尾段更重要。
		if(MaxLen > 0 && Name.Length > MaxLen){
			Name = Name[..MaxLen];
		}
		return Name;
	}

	private static partial str Sanitize(str Text){
		if(str.IsNullOrWhiteSpace(Text)){
			return "x";
		}
		var Sb = new StringBuilder(Text.Length);
		foreach(var C in Text){
			Sb.Append(char.IsLetterOrDigit(C) || C == '_' || C == '-' ? C : '_');
		}
		return Sb.ToString();
	}
}
