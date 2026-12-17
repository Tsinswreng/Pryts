namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
從標準輸入讀到的一行。

*為何不直接用 `StreamReader.ReadLineAsync`*: 那個 API 不接受
{{nameof(CT)}}, 客戶端斷線或行程要停時無法把阻塞中的讀取叫醒;
而且它把「超長行」當成正常輸入, 一張大圖片的 Base64 會直接把記憶體吃光。
本型別把這兩件事顯式化: 讀取可取消, 超長行以 {{nameof(TooLong)}} 標出而非靜默截斷。
""")]
public class AcpLine {
	[Doc("行內容(已去掉換行與結尾的 \\r); 超長被丟棄時為 null。")]
	public str? Text { get; set; }
	[Doc("本行超過長度上限, 內容已丟棄; 呼叫方應回一個解析錯誤並繼續讀下一行。")]
	public bool TooLong { get; set; }
}

[Doc("""
按換行切分的輸入讀取器: 一行一條 JSON-RPC 訊息。

*為何要自己管緩衝*: 訊息可能分批到達(一次 read 只給半行), 也可能一行很大。
本類維持一份可增長的位元組緩衝, 跨多次 read 拼出一整行, 並用 UTF-8 解碼,
故多位元組字元被切成兩半也不會亂碼。
*上限*: 超過 {{nameof(MaxLineBytes)}} 的行不再累積, 直接丟到換行為止,
回一個 {{nameof(AcpLine.TooLong)}} 的結果讓上層報錯; 連線不會因此斷掉。

*為何不用現成庫(BCL 的 StreamReader 或協議庫)*:
1. `StreamReader.ReadLineAsync` 不吃 CT——stdin 的阻塞讀取無法被「行程要停」叫醒,
   這對無界面進程的乾淨退出是硬要求;
2. 超長行防護必須在「位元組層」做——等到 ReadLine 拼出整行再判長度,
   一張大圖的 Base64 已經進了記憶體; 本類在累積途中就能丟棄;
3. ACP 的 stdio 形態就一行一條 JSON, 沒有多行摺疊、欄位語義這些值得引入
   協議庫的複雜度; 位元組緩衝的狀態機不到百行且有測試釘住。
""")]
public partial class AcpLineReader {
	[Doc("單次向底層流要的位元組數; 夠小以免白佔記憶體, 夠大以免一行要讀很多次。")]
	const i32 ChunkBytes = 4096;

	[Doc("換行的位元組值; 協議規定一行一條, 故只認 LF, 結尾的 CR 另外去掉。")]
	const u8 Newline = (u8)'\n';

	[Doc("底層輸入流; 由宿主給, 通常是 stdin。")]
	public Stream In { get; set; }

	[Doc("單行位元組上限; 超過即丟棄該行。必須大於 0。")]
	public i32 MaxLineBytes { get; set; }

	[Doc("跨多次 read 累積的本行位元組。")]
	u8[] Buf;

	[Doc("緩衝中有效資料的起點; 讀走一行後前移, 避免每次都搬整個緩衝。")]
	i32 Start;

	[Doc("緩衝中有效資料的終點(不含)。")]
	i32 End;

	[Doc("本行已超過上限, 正在丟棄直到下一個換行。")]
	bool Discarding;

	[Doc("""
	建一個讀取器。

	#Prm[In][輸入流]
	#Prm[MaxLineBytes][單行上限, 位元組]
	#Throw[ArgumentOutOfRangeException][上限不是正數時]
	""")]
	public partial AcpLineReader(Stream In, i32 MaxLineBytes);

	[Doc("""
	讀下一行。

	*回傳語義*: null 表示已到流結尾; 否則是一行(可能是空行, 也可能是超長被丟棄的標記)。
	*取消*: 傳進來的 {{nameof(Ct)}} 一取消, 阻塞中的讀取立刻以
	`OperationCanceledException` 結束, 不會把執行緒卡住。

	#Prm[Ct][取消令牌]
	#Rtn[下一行; 流結尾為 null]
	""")]
	public partial Task<AcpLine?> ReadAsync(CT Ct);
}
