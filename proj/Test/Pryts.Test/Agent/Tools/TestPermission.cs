namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測權限模式與工具註冊表，且只有聲明；實現見 `TestPermission.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterPermission();

	[Doc("只讀模式下讀檔照常放行。")]
	public partial Task<nil> ReadOnly_ReadFile_Allowed(obj? O);

	[Doc("只讀模式下找檔與搜內容照常放行。")]
	public partial Task<nil> ReadOnly_GlobAndGrep_Allowed(obj? O);

	[Doc("只讀模式下寫檔、改檔、bash 一律拒絕，且訊息說明當前模式。")]
	public partial Task<nil> ReadOnly_Mutations_RejectedWithMode(obj? O);

	[Doc("完全權限模式下改檔放行。")]
	public partial Task<nil> Full_Edit_Allowed(obj? O);

	[Doc("註冊表要能按名查找全部九個工具。")]
	public partial Task<nil> Registry_FindsAllTools(obj? O);

	[Doc("重名工具要在構造時就拋錯。")]
	public partial Task<nil> Registry_DuplicateName_Throws(obj? O);
}
