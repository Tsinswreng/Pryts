namespace Pryts.Biz.Agent.Tools;

using System.Diagnostics;
using System.Text;
using Tsinswreng.CsCore;

[Doc("""
背景任務管理器：管理由 `bash` 工具以後台方式啟動的進程。

*為何要有一個管理器*：進程一旦脫離一次工具呼叫，輸出的讀取、退出碼的回收、
超時與終止都必須有人持續負責。若每次 job_output 才去碰進程，
模型沒讀的那段輸出會把管道塞滿，進程就永遠卡住。

*單例、執行緒安全*：同一輪可能並行執行多個工具，每個工具都可能起任務；
所有共享狀態都在鎖內，鎖的粒度是「管理器字典」與「單個任務」兩層。

*按會話隔離*：任務記住啟動它的會話 id，`List`／`Read`／`Kill` 都只能看到本會話的任務。
一個會話不能讀或殺另一個會話的進程。

*輸出上限*：每個任務最多保留 1,000,000 個字符；超過的部分丟棄並標記，
避免長時間跑的任務把記憶體吃光。
""")]
public partial class SvcJobs : IDisposable {
	[Doc("單個任務允許保留的輸出字符數上限。")]
	public const i32 MaxOutputChars = 1_000_000;

	[Doc("任務完整輸出在記憶體中的上限；超過後只保留已寫入 spill 的檔案。")]
	public const i32 MaxFullChars = 8 * 1024 * 1024;

	[Doc("每個會話最多保留的已結束任務數；超過時丟棄最舊的，避免長會話一路累積。")]
	public const i32 MaxFinishedJobsPerSess = 32;

	[Doc("已結束任務的保留時長；逾時從管理器移除並釋放進程句柄。")]
	public static readonly TimeSpan FinishedRetention = TimeSpan.FromMinutes(10);

	[Doc("輸出被截斷時用來落完整全文；可為 null（例如測試或未接存儲）。")]
	public SvcSpill? Spill {get;set;}

	[Doc("任務列表的鎖；只保護字典本身，不保護單個任務的輸出。")]
	readonly obj _Gate = new();

	[Doc("全部任務，鍵為任務 id。")]
	readonly Dictionary<str, JobState> _Jobs = new(StringComparer.Ordinal);

	[Doc("任務 id 的自增序號；只增不減，id 在進程內唯一。")]
	i32 _NextSeq;

	[Doc("任務的對外快照。")]
	public class JobInfo {
		[Doc("任務 id。")]
		public str Id {get;set;} = "";
		[Doc("啟動它的會話 id。")]
		public str SessId {get;set;} = "";
		[Doc("原始命令。")]
		public str Command {get;set;} = "";
		[Doc("啟動時的工作目錄。")]
		public str Cwd {get;set;} = "";
		[Doc("啟動時刻，Unix 毫秒。")]
		public i64 StartedAtMs {get;set;}
		[Doc("結束時刻，Unix 毫秒；仍在跑時為 null。")]
		public i64? EndedAtMs {get;set;}
		[Doc("是否仍在跑。")]
		public bool Running {get;set;}
		[Doc("退出碼；仍在跑或無法取得時為 null。")]
		public i32? ExitCode {get;set;}
		[Doc("是否因超時被終止。")]
		public bool TimedOut {get;set;}
		[Doc("目前已累積的輸出字符數。")]
		public i64 OutputChars {get;set;}
		[Doc("輸出是否已因上限被截斷。")]
		public bool OutputTruncated {get;set;}
		[Doc("完整輸出落檔的路徑；未截斷或落檔失敗時為空串。")]
		public str SpillPath {get;set;} = "";
	}

	[Doc("讀取任務輸出的結果。")]
	public class JobRead {
		[Doc("任務是否存在（且屬於本會話）。")]
		public bool Found {get;set;}
		[Doc("從 `since` 到當前末尾的輸出。")]
		public str Content {get;set;} = "";
		[Doc("本次讀取之後的新偏移；下次把它傳回 `since`。")]
		public i64 NextOffset {get;set;}
		[Doc("讀取當下任務是否仍在跑。")]
		public bool Running {get;set;}
		[Doc("退出碼；仍在跑時為 null。")]
		public i32? ExitCode {get;set;}
		[Doc("是否因超時被終止。")]
		public bool TimedOut {get;set;}
		[Doc("輸出是否已因上限被截斷。")]
		public bool OutputTruncated {get;set;}
		[Doc("完整輸出落檔的路徑；未截斷或落檔失敗時為空串。")]
		public str SpillPath {get;set;} = "";
		[Doc("spill 檔的字符數。")]
		public i64 SpillChars {get;set;}
	}

	[Doc("終止任務的結果。")]
	public class JobKillResult {
		[Doc("任務是否存在（且屬於本會話）。")]
		public bool Found {get;set;}
		[Doc("是否真的發出了終止。")]
		public bool Killed {get;set;}
		[Doc("給模型看的說明。")]
		public str Message {get;set;} = "";
	}

	[Doc("單個任務的內部狀態；對外只暴露快照。")]
	sealed class JobState {
		[Doc("任務 id。")]
		public str Id = "";
		[Doc("啟動它的會話 id。")]
		public str SessId = "";
		[Doc("原始命令。")]
		public str Command = "";
		[Doc("啟動時的工作目錄。")]
		public str Cwd = "";
		[Doc("自增序號；用於穩定排序。")]
		public i32 Seq;
		[Doc("啟動時刻，Unix 毫秒。")]
		public i64 StartedAtMs;
		[Doc("任務狀態的鎖；保護下列可變欄位與輸出。")]
		public readonly obj Gate = new();
		[Doc("進程本體；終止後仍保留以讀退出碼。")]
		public Process? Proc;
		[Doc("合併後的 stdout／stderr（受上限）。")]
		public readonly StringBuilder Output = new();
		[Doc("完整輸出；不受上限，任務結束時若被截斷就落檔。")]
		public readonly StringBuilder Full = new();
		[Doc("完整輸出落檔的路徑；未截斷時為空串。")]
		public str SpillPath = "";
		[Doc("stdout／stderr 的讀取工作；進程結束後要先等它們收尾。")]
		public Task? OutPump;
		public Task? ErrPump;
		[Doc("串流 spill；沒有 Spill 服務或開啟失敗時為 null。")]
		public ToolSpillStream? SpillStream;
		[Doc("輸出行的非阻塞佇列；由背景寫入器消費。")]
		public System.Threading.Channels.Channel<str>? SpillQueue;
		[Doc("背景 spill 寫入工作；進程結束後要等它收尾。")]
		public Task? SpillTask;
		[Doc("完整輸出是否已超過記憶體上限。")]
		public bool FullTruncated;
		[Doc("結束收尾是否已開始；避免 Exited 與 HasExited 兩條路重入。")]
		public i32 ExitHandled;
		[Doc("是否仍在跑。")]
		public bool Running = true;
		[Doc("退出碼；未結束時為 null。")]
		public i32? ExitCode;
		[Doc("結束時刻，Unix 毫秒；未結束時為 null。")]
		public i64? EndedAtMs;
		[Doc("是否因超時被終止。")]
		public bool TimedOut;
		[Doc("輸出是否已因上限被截斷。")]
		public bool OutputTruncated;
		[Doc("進程結束時完成；等待輸出時用。")]
		public readonly TaskCompletionSource Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
	}

	[Doc($$"""
	啟動一個後台 bash 進程。
	#Prm[{{nameof(SessId)}}][啟動它的會話 id。]
	#Prm[{{nameof(Command)}}][要執行的命令。]
	#Prm[{{nameof(Cwd)}}][工作目錄。]
	#Prm[{{nameof(BashPath)}}][bash 可執行檔路徑。]
	#Prm[{{nameof(TimeoutMs)}}][超時毫秒；`<= 0` 表示不設超時。]
	#Rtn[任務 id。]
	#Throw[{{nameof(System.ComponentModel.Win32Exception)}}][進程起不來時原樣拋給工具層轉成錯誤結果。]
	""")]
	public partial str Start(str SessId, str Command, str Cwd, str BashPath, i64 TimeoutMs);

	[Doc("列出本會話的全部任務，按啟動順序。")]
	public partial IList<JobInfo> List(str SessId);

	[Doc($$"""
	讀取任務輸出。
	#Prm[{{nameof(SessId)}}][會話 id；任務不屬於它時視同不存在。]
	#Prm[{{nameof(JobId)}}][任務 id。]
	#Prm[{{nameof(Since)}}][從哪個字符偏移開始讀；負值夾到 0。]
	#Prm[{{nameof(Wait)}}][為真時等任務結束或等待超時。]
	#Prm[{{nameof(WaitTimeoutMs)}}][等待上限毫秒；`<= 0` 表示一直等到結束。]
	#Rtn[輸出快照。]
	""")]
	public partial Task<JobRead> Read(str SessId, str JobId, i64 Since, bool Wait, i64 WaitTimeoutMs, CT Ct);

	[Doc("終止本會話的一個任務及其整個進程樹。")]
	public partial JobKillResult Kill(str SessId, str JobId);

	[Doc($$"""
	終止本會話的全部任務；會話被中止或結束時呼叫。
	#Rtn[實際發出終止的任務數。]
	""")]
	public partial i32 KillSess(str SessId);

	[Doc("終止全部任務並釋放進程句柄。")]
	public partial void Dispose();
}
