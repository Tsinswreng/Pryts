using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 本文件只測 HeadlessArgs.TryParse；聲明在本檔，實現在 TestHeadlessArgs.Impl.cs。
public partial class TestHeadless {
	public partial void RegisterHeadlessArgs();

	[Doc("`--run` 帶全部選項：提示詞、工作目錄、模型、JSON 都解析到正確欄位。")]
	public partial Task<nil> Args_Run_ParsesAllOptions(obj? O);

	[Doc("`--name=value` 形式與 `--session` 續用會話。")]
	public partial Task<nil> Args_EqualsForm_And_Session(obj? O);

	[Doc("選項缺少值時失敗，並指出是哪個選項。")]
	public partial Task<nil> Args_MissingValue_Error(obj? O);

	[Doc("未知選項直接失敗，不做猜測。")]
	public partial Task<nil> Args_UnknownOption_Error(obj? O);

	[Doc("兩個模式都不給時失敗。")]
	public partial Task<nil> Args_NoMode_Error(obj? O);

	[Doc("`--run` 與 `--list` 同時給時失敗。")]
	public partial Task<nil> Args_BothModes_Error(obj? O);

	[Doc("`--list` 配上只有 `--run` 才有意義的選項時失敗。")]
	public partial Task<nil> Args_ListWithRunOptions_Error(obj? O);

	[Doc("`--delete <id>` 解析成刪除模式。")]
	public partial Task<nil> Args_Delete_Parsed(obj? O);

	[Doc("`--delete` 與 `--run` 同時給時失敗。")]
	public partial Task<nil> Args_Delete_WithRun_Error(obj? O);

	[Doc("`--sys-prompt` 與 `--cfg` 在 `--run` 下解析成功。")]
	public partial Task<nil> Args_SysPrompt_And_Cfg_Parsed(obj? O);

	[Doc("`--sys-prompt` 只能配 `--run`；配 `--list`／`--delete` 要失敗。")]
	public partial Task<nil> Args_SysPrompt_OnlyWithRun(obj? O);
}
