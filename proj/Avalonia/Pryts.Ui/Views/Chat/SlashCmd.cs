namespace Pryts.Ui.Views.Chat;

using Tsinswreng.CsCore;

[Doc("斜線命令的種類。")]
public enum ESlashCmdKind {
	[Doc("不是命令；照普通文字送給模型。")]
	None,
	[Doc("`/clear`：開一個同工作目錄的新會話。")]
	Clear,
	[Doc("`/compact`：立即壓縮上下文。")]
	Compact,
	[Doc("`/model [名稱]`：顯示或切換本會話模型。")]
	Model,
	[Doc("`/perm [full|readonly]`：顯示或切換權限模式。")]
	Perm,
	[Doc("`/cwd [路徑]`：顯示目前工作目錄，或切換本會話的工作目錄（記入日誌）。")]
	Cwd,
	[Doc("以斜線開頭但認不得的命令；不送模型。")]
	Unknown,
}

[Doc("""
一條已解析的斜線命令。

*為何獨立成純函數*: 命令解析只依賴字串，與 Vm、引擎都無關；
抽出來之後「`/model foo` 解析成什麼」可以單獨測，不必啟動整條發送流程。

*命令不是訊息*: 解析結果由 `VmChat` 執行，既不進會話日誌，也不送給模型。
""")]
public partial class SlashCmd {
	[Doc("命令種類。")]
	public ESlashCmdKind Kind { get; set; }

	[Doc("命令名（不含斜線，已轉小寫）；不是命令時為空。")]
	public str Name { get; set; } = "";

	[Doc("命令後面的參數（已 trim）；沒有參數時為空字串。")]
	public str Arg { get; set; } = "";

	[Doc("原始輸入；錯誤訊息要原樣回顯時用它。")]
	public str Raw { get; set; } = "";

	[Doc($$"""
	解析使用者輸入。
	#Prm[{{nameof(Text)}}][輸入框的原文。]
	#Rtn[解析結果；不以斜線開頭時 {{nameof(Kind)}} 為 {{nameof(ESlashCmdKind.None)}}。]
	""")]
	public static partial SlashCmd Parse(str? Text);

	[Doc("可用命令的說明；未知命令時整段回給使用者。")]
	public static partial str Usage();
}
