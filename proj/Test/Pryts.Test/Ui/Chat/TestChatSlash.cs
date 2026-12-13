using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Ui.Chat;

// 本文件只測斜線命令；聲明在本檔，實現在 TestChatSlash.Impl.cs。
public partial class TestVmChat {
	public partial void RegisterChatSlash();

	[Doc("純解析：種類、名稱、參數；不以斜線開頭時是 None。")]
	public partial Task<nil> Slash_Parse_Basics(obj? O);

	[Doc("`/clear` 開一個同 cwd／同模型的新會話並切過去，不送模型。")]
	public partial Task<nil> Slash_Clear_NewSessionSameCwd(obj? O);

	[Doc("`/compact` 無視閾值立即壓縮，結果以提示氣泡回報。")]
	public partial Task<nil> Slash_Compact_ForcesAndReports(obj? O);

	[Doc("`/model` 無參數顯示當前模型，有參數寫回會話中繼資料。")]
	public partial Task<nil> Slash_Model_ShowsAndSwitches(obj? O);

	[Doc("`/perm` 無參數顯示當前權限，有參數寫入並回顯。")]
	public partial Task<nil> Slash_Perm_ShowsAndSwitches(obj? O);

	[Doc("未知命令只回提示與命令清單，不送模型。")]
	public partial Task<nil> Slash_Unknown_NotSent(obj? O);

	[Doc("不以斜線開頭的文字照常送給模型。")]
	public partial Task<nil> Slash_NormalText_SendsToModel(obj? O);
}
