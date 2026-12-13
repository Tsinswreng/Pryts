namespace Pryts.Test.Agent.Tools;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測找檔與搜內容兩個工具，且只有聲明；實現見 `TestGlobGrep.Impl.cs`。
""")]
public partial class TestTools {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterGlobGrep();

	[Doc("`*.cs` 要在任意深度匹配，且跳過 bin／obj／.git。")]
	public partial Task<nil> Glob_DoubleStarAndSkipDirs(obj? O);

	[Doc("含 `/` 的模式要相對根目錄錨定，不跨層。")]
	public partial Task<nil> Glob_AnchoredPattern_DoesNotCrossSegments(obj? O);

	[Doc("超過上限時要截斷並說明。")]
	public partial Task<nil> Glob_Limit_ReportsTruncation(obj? O);

	[Doc("搜內容要回 `檔案:行號:內容`，且按檔案與行號排序。")]
	public partial Task<nil> Grep_ReturnsFileLineContent(obj? O);

	[Doc("ignoreCase 要生效。")]
	public partial Task<nil> Grep_IgnoreCase_MatchesCaseInsensitively(obj? O);

	[Doc("glob 過濾器要只搜符合檔名的檔案。")]
	public partial Task<nil> Grep_GlobFilter_LimitsFiles(obj? O);

	[Doc("非法正則要回錯誤，不能拋出。")]
	public partial Task<nil> Grep_InvalidRegex_ReturnsError(obj? O);

	[Doc("二進位檔要跳過，即使裡面有可匹配的位元組。")]
	public partial Task<nil> Grep_SkipsBinaryFiles(obj? O);

	[Doc("命中數超過 maxResults 要截斷並說明。")]
	public partial Task<nil> Grep_MaxResults_ReportsTruncation(obj? O);
}
