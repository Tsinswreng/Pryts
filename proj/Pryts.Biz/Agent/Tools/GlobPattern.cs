namespace Pryts.Biz.Agent.Tools;

using System.Text.RegularExpressions;
using Tsinswreng.CsCore;

[Doc("""
glob 模式的編譯與比對。

*語法*：`*` 匹配單層內任意字符、`?` 匹配單個字符、`**` 匹配任意層、
`[...]` 為字符類（`!` 開頭表示取反）。其餘字符按字面量處理。

*無 `/` 的模式匹配檔名*：`*.cs` 應該在任意深度都找得到，這是使用者對 glob 的直覺；
若把 `*.cs` 當成錨定在根目錄，會得到「甚麼都找不到」的挫折感。
含 `/` 的模式則相對根目錄錨定，`sub/*.cs` 只匹配 `sub` 下一層。

*大小寫*：Windows 上不分大小寫（跟檔案系統一致），其他平臺分大小寫。
""")]
public sealed partial class GlobPattern {
	[Doc("編譯後的正則；未成功建立時為 null。")]
	Regex? _Regex;

	[Doc("為真時只拿檔名去比對，忽略目錄部分。")]
	bool _MatchBasename;

	[Doc($$"""
	編譯 glob 模式。
	#Prm[{{nameof(Pattern)}}][glob 模式；`\` 會被當成路徑分隔符。]
	#Prm[{{nameof(Err)}}][失敗原因；成功時為 null。]
	#Rtn[可重複使用的比對器；模式為空或語法不合法時回 null。]
	""")]
	public static partial GlobPattern? TryCreate(str Pattern, out str? Err);

	[Doc($$"""
	判斷相對路徑是否符合本模式。
	#Prm[{{nameof(Rel)}}][相對根目錄的路徑，分隔符為 `/`。]
	#Rtn[是否符合。]
	""")]
	public partial bool IsMatch(str Rel);
}
