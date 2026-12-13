using System.IO;
using Pryts.Server.Headless;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 本文件只測 HeadlessOutput 的輸出格式；聲明在本檔，實現在 TestHeadlessOutput.Impl.cs。
public partial class TestHeadless {
	public partial void RegisterHeadlessOutput();

	[Doc("人類可讀模式：正文只進標準輸出，工具與輪次摘要只進標準錯誤。")]
	public partial Task<nil> Output_HumanMode_SplitsStreams(obj? O);

	[Doc("JSON 模式：所有事件逐行進標準輸出，標準錯誤保持乾淨。")]
	public partial Task<nil> Output_JsonMode_AllEventsToStdout(obj? O);

	[Doc("工具摘要：單行、帶工具名、超長截斷、失敗有標記。")]
	public partial Task<nil> Output_ToolLines_SummarizeAndClip(obj? O);

	[Doc("會話列表一行：id、標題（空則佔位）、本地時間，共三欄。")]
	public partial Task<nil> Output_ListLine_FormatsMeta(obj? O);

	[Doc("缺 API 金鑰時給出可操作提示；一般錯誤不多話。")]
	public partial Task<nil> Output_ErrHint_ForApiKey(obj? O);

	[Doc("捕獲輸出的一組 writer：把標準輸出／錯誤換成記憶體，測試才好斷言。")]
	public sealed class Captured {
		[Doc("標準輸出緩衝。")]
		public StringWriter Stdout { get; } = new();

		[Doc("標準錯誤緩衝。")]
		public StringWriter Stderr { get; } = new();

		[Doc("被測的輸出端；兩個 writer 都指向本物件的緩衝。")]
		public HeadlessOutput Output { get; }

		[Doc("建構子；Json 決定走事件流還是人類可讀摘要。")]
		public Captured(bool Json) {
			Output = new HeadlessOutput {
				Json = Json,
				Out = Stdout,
				Err = Stderr,
			};
		}
	}
}
