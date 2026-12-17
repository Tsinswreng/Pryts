namespace Pryts.Biz.Agent;

using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(SvcSpill)}} 的路徑策略擴展。

*為何收斂*: spill 檔的路徑拼裝(`sessions/{id}/spill/{ULID}.txt`)與會話 id 校驗
原先在 {{nameof(SvcSpill.SpillAsync)}} 與 {{nameof(Tools.ToolSpillStream)}} 各寫一份。
兩份一旦漂移(例如目錄名改了、校驗寬嚴不一), 一次寫進去、另一次讀不回來,
模型按 spill 提示裏的路徑去 read 會撲空。路徑只有一個出處後, 這類漂移在編譯層面就不存在。

*放在擴展而非成員*: 路徑策略基於 {{nameof(SvcSpill)}} 的既有成員
({{nameof(SvcSpill.SessionsRoot)}})推導, 是寫法上的收斂而非新能力, 按規範置於 XxxExtn。
""")]
public static partial class SvcSpillExtn{
	[Doc($$"""
	會話 id 是否能安全地充當路徑片段。
	非空、非 `.`／`..`、不含路徑分隔符與磁碟代號——
	否則一個帶 `../` 的 id 就能把 spill 寫到 sessions 之外。
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Rtn[可安全作為單層路徑片段為真。]
	""")]
	public static partial bool IsValidSessId(str SessId);

	[Doc($$"""
	在指定會話的 spill 目錄下規劃一個新的落檔路徑(不建立檔案)。
	#Prm[{{nameof(Spill)}}][落檔服務; 取根目錄用。]
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Prm[{{nameof(Path)}}][規劃出的絕對路徑; 失敗時為空串。]
	#Prm[{{nameof(Err)}}][失敗原因; 成功時為 null。]
	#Rtn[規劃成功為真; id 不合法或根目錄不可用時為假。]
	""")]
	public static partial bool TryMkSpillPath(
		SvcSpill Spill
		,str SessId
		,out str Path
		,out str? Err
	);
}
