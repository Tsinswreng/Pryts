namespace Pryts.Core.Agent;

using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(IToolCtx)}} 的默認實現：一次調用期間不變的幾個事實。

*為何每一批工具調用新建一個*: 權限模式在輪次進行中可能被切換，故它取的是「這一批開跑當下」的值；
整批工具看到同一種模式，語義上比「並行途中各自改判」好解釋。
""")]
public class SvcToolCtx : IToolCtx {
	[Doc("本次調用所屬的會話 id。")]
	public str SessId { get; set; } = "";

	[Doc("本次調用所屬的工作目錄絕對路徑。")]
	public str Cwd { get; set; } = "";

	[Doc("執行當下的權限模式；有副作用的工具必須自己檢查。")]
	public EPermMode Perm { get; set; }
}
