namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測讀檔、寫檔、改檔三個工具，且只有聲明；實現見 `TestReadWriteEdit.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterReadWriteEdit();

	[Doc("offset 與 limit 要只回指定範圍，且每行帶行號。")]
	public partial Task<nil> Read_OffsetAndLimit_ReturnsNumberedRange(obj? O);

	[Doc("不存在的檔案要回錯誤，而不是空內容。")]
	public partial Task<nil> Read_MissingFile_ReturnsError(obj? O);

	[Doc("含 NUL 的二進位檔要拒讀並說明原因。")]
	public partial Task<nil> Read_BinaryFile_ReturnsError(obj? O);

	[Doc("缺參數、型別錯、JSON 語法錯都要回清楚的錯誤訊息。")]
	public partial Task<nil> Read_BadArgs_ReturnsClearError(obj? O);

	[Doc("超過 2000 行要截斷，並提示下一個 offset。")]
	public partial Task<nil> Read_LineCap_TruncatesAt2000(obj? O);

	[Doc("寫檔要自動建立上層目錄。")]
	public partial Task<nil> Write_CreatesParentDirectories(obj? O);

	[Doc("只讀模式下寫檔要被拒絕，且不留下檔案。")]
	public partial Task<nil> Write_ReadOnly_Rejected(obj? O);

	[Doc("唯一匹配要正常替換。")]
	public partial Task<nil> Edit_UniqueMatch_Replaces(obj? O);

	[Doc("零匹配要回錯並報 0 次。")]
	public partial Task<nil> Edit_NoMatch_ReportsZero(obj? O);

	[Doc("多次匹配且未開 replaceAll 要回錯，檔案不得改動。")]
	public partial Task<nil> Edit_MultipleMatches_RejectedAndUnchanged(obj? O);

	[Doc("replaceAll 要替換全部匹配。")]
	public partial Task<nil> Edit_ReplaceAll_ReplacesEveryMatch(obj? O);

	[Doc("CRLF 檔案要維持 CRLF，即使模型給的 old/new 用 LF。")]
	public partial Task<nil> Edit_CrlfFile_PreservesCrlf(obj? O);

	[Doc("混合換行檔案只對齊被替換片段, 其餘區域位元組原樣保留(不做整檔歸一)。")]
	public partial Task<nil> Edit_MixedNewlines_PreservesUntouchedRegions(obj? O);

	[Doc("超過 10 MiB 的檔案要拒讀, 並建議改用 grep。")]
	public partial Task<nil> Read_OversizeFile_RejectedWithHint(obj? O);

	[Doc("工作目錄外的路徑要拒絕，並說明限制。")]
	public partial Task<nil> Read_OutsideCwd_Rejected(obj? O);
}
