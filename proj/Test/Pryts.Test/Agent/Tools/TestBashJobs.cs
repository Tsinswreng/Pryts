namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測 bash 與背景任務五個工具（bash／job_list／job_output／job_kill），
且只有聲明；實現見 `TestBashJobs.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterBashJobs();

	[Doc("stdout 與 stderr 要合併，非零退出碼要回報。")]
	public partial Task<nil> Bash_ExitCodeAndMergedOutput(obj? O);

	[Doc("只讀模式下 bash 要被拒絕。")]
	public partial Task<nil> Bash_ReadOnly_Rejected(obj? O);

	[Doc("超時要終止整個進程樹並回報。")]
	public partial Task<nil> Bash_Timeout_KillsTree(obj? O);

	[Doc("背景任務要能讀輸出、列清單、終止已結束的任務。")]
	public partial Task<nil> Bash_Background_ReadAndKill(obj? O);

	[Doc("背景任務的 timeout_ms 要生效。")]
	public partial Task<nil> Bash_Background_Timeout(obj? O);

	[Doc("任務清單與操作要按會話隔離。")]
	public partial Task<nil> Bash_JobSessionIsolation(obj? O);

	[Doc("Windows 上 PATH 沒有 bash.exe 時要回可操作的錯誤。")]
	public partial Task<nil> BashLocator_NotFound_ExplainsFix(obj? O);

	[Doc("背景任務截斷後要寫 spill，job_output 要附路徑。")]
	public partial Task<nil> Bash_Background_Truncated_Spills(obj? O);

	[Doc("BashOutput 遇到超長單行要截斷並標記，不能吃滿記憶體。")]
	public partial Task<nil> BashOutput_LongLine_Truncated(obj? O);
}
