namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測「輸出溢出落檔」與路徑圍籬，且只有聲明；實現見 `TestSpill.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterSpill();

	[Doc("read 截斷時要把整份檔案落檔，回傳訊息含路徑，且能用 read 讀回。")]
	public partial Task<nil> Read_Truncated_SpillsFullFile(obj? O);

	[Doc("read 未截斷時不要落檔。")]
	public partial Task<nil> Read_NotTruncated_NoSpill(obj? O);

	[Doc("glob 截斷時要把完整路徑清單落檔。")]
	public partial Task<nil> Glob_Truncated_SpillsFullList(obj? O);

	[Doc("grep 截斷時要把完整命中清單落檔。")]
	public partial Task<nil> Grep_Truncated_SpillsFullMatches(obj? O);

	[Doc("bash 截斷時要把完整輸出落檔。")]
	public partial Task<nil> Bash_Truncated_SpillsFullOutput(obj? O);
}
