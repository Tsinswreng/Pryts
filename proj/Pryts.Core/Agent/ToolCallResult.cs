namespace Pryts.Core.Tools;

using Tsinswreng.CsCore;

[Doc("工具執行的結果。失敗也走這裡回填給模型, 不拋到循環外。")]
public class ToolOut{
	[Doc("給模型看的正文。")]
	public str Content {get;set;} = "";
	[Doc("是否為失敗。")]
	public bool IsError {get;set;}
}
