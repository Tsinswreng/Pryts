namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 bash 命令閘門，且只有聲明；實現見 `TestBashGate.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterBashGate();

	[Doc("危險的 git 寫操作要被閘門拒絕，且不執行。")]
	public partial Task<nil> Bash_Gate_BlocksGitWrite(obj? O);

	[Doc("讀取類命令要放行。")]
	public partial Task<nil> Bash_Gate_AllowsReadOnly(obj? O);

	[Doc("`allow_dangerous: true` 要放行並在結果標明已繞過。")]
	public partial Task<nil> Bash_Gate_AllowDangerous_Bypasses(obj? O);

	[Doc("自訂規則 JSON 自身要生效（命中攔截、未命中放行）。")]
	public partial Task<nil> Bash_Gate_CustomRules(obj? O);

	[Doc("自訂規則 JSON 要疊加在內建規則之上，不得替換掉內建攔截。")]
	public partial Task<nil> Bash_Gate_CustomRules_StillAppliesBuiltins(obj? O);

	[Doc("git tag／git branch 的建立操作要攔，純列出要放行。")]
	public partial Task<nil> Bash_Gate_TagAndBranchCreation(obj? O);

	[Doc("缺少 description 要拒絕，避免工具行沒有 UI 摘要。")]
	public partial Task<nil> Bash_Args_MissingDescriptionRejected(obj? O);
}
