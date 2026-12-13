namespace Pryts.Server.Headless;

using Tsinswreng.CsCore;

[Doc("無界面模式要做的事。")]
public enum EHeadlessMode {
	[Doc("跑一輪提示詞。")]
	Run,
	[Doc("列出會話。")]
	List,
	[Doc("刪除一個會話。")]
	Delete,
}

[Doc($$"""
無界面模式的命令列參數。

*形狀*: 三個子命令——帶提示詞的 `--run`、`--list` 與 `--delete`。
*為何不用通用命令列框架*: 這裡只有六個選項，自己解析比引入一套依賴與它的 AOT 風險便宜；
而且解析結果要能單獨測，手寫的最直接。
""")]
public partial class HeadlessArgs {
	[Doc("要做的事。")]
	public EHeadlessMode Mode { get; set; } = EHeadlessMode.Run;

	[Doc("`--run` 的提示詞；`--list` 時為 null。")]
	public str? Prompt { get; set; }

	[Doc("`--cwd` 指定的工作目錄；null 表示用引擎默認（進程當前目錄）。")]
	public str? Cwd { get; set; }

	[Doc("`--model` 指定的模型；null 表示用會話或全局設定。")]
	public str? Model { get; set; }

	[Doc("`--session` 續用的會話 id；null 表示新建會話。")]
	public str? SessionId { get; set; }

	[Doc("`--delete` 要刪的會話 id。")]
	public str? DeleteId { get; set; }

	[Doc("`--sys-prompt` 指定的會話級系統提示覆寫；null 表示不動。")]
	public str? SysPrompt { get; set; }

	[Doc("`--cfg` 指定的配置檔路徑；null 表示用默認位置。")]
	public str? CfgPath { get; set; }

	[Doc("`--json`：事件以 JSONL 逐條寫到標準輸出。")]
	public bool Json { get; set; }

	[Doc("`--verbose`：連引擎日誌與堆棧一起印到標準錯誤；默認只給一行可讀的錯誤。")]
	public bool Verbose { get; set; }

	[Doc($$"""
	解析命令列。
	#Prm[{{nameof(Args)}}][不含程式名的參數序列。]
	#Prm[{{nameof(Parsed)}}][解析結果；失敗時為一個空物件。]
	#Prm[{{nameof(Error)}}][失敗原因；成功時為 null。]
	#Rtn[是否解析成功。]
	""")]
	public static partial bool TryParse(IList<str> Args, out HeadlessArgs Parsed, out str? Error);

	[Doc("用法說明；參數錯時印到標準錯誤。")]
	public static partial str Usage();
}
