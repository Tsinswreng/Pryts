namespace Pryts.Ui.Views.Chat;

using System.Collections.ObjectModel;
using Pryts.Core.Agent;
using Pryts.Core.Infra;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

[Doc("""
對話區的 ViewModel：消息流、串流、工具卡片、輸入與取消。

*唯一入口不變*：主窗體切換會話時只呼叫 `OpenSession(str)`；本類自己負責取消上一條跟隨、
清空並重新載入歷史。視圖不碰「哪些事件變成哪種氣泡」的規則。

*歷史從 `IAgentSvc.Follow` 來*: 跟隨一開始會回放既有事件，之後推送本輪實時事件。
發送時 `IAgentSvc.Prompt` 的事件接收端也會收到同一批已提交事件，故一律用事件 id 去重，
兩條來源不會讓同一條訊息出現兩次。

*增量只走接收端*: `OnDelta` 的文字／思考增量接到當前助手氣泡；日誌裡只留最終完整回覆，
故切換會話重載後看到的是完整訊息，不會是一堆碎片。

*串流不重建控件樹*: 增量只改助手氣泡的 `Text`，控件只在「新增一項」時才建立；
氣泡本身由 `Items` 的虛擬化清單管理。

*重新生成*: 分叉到最後一條用戶訊息之前，在新會話上重發，日誌不會多一條重複輸入。

*斜線命令*: 輸入以 `/` 開頭時先當命令處理，不送模型、不進日誌；
認不得的命令回「未知命令」並列出可用命令。命令的結果以系統提示氣泡顯示。
""")]
public partial class VmChat : AppVmBase, IMk<VmChat> {

	[Doc("供 `Mk()` 使用的無參構造器；會嘗試從容器解析 `IAgentSvc`，取不到就留 null。")]
	protected partial VmChat();

	[Doc("依賴注入用的構造器；只依賴會話服務。")]
	public partial VmChat(IAgentSvc Agent);

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它。")]
	public static partial VmChat Mk();

	[Doc("""
	測試與預覽用的建立方式：直接給服務或 null，不碰全域容器。
	*為何存儲與壓縮器可選*: 只有斜線命令會用到它們；一般發送只需要會話服務。
	""")]
	public static partial VmChat Mk(
		IAgentSvc? Agent,
		ISessionStore? Store = null,
		ICompactor? Compactor = null
	);

	[Doc("會話服務；容器未註冊時為 null，此時發送與跟隨都變成空操作並在狀態列說明。")]
	public IAgentSvc? Agent { get; set; }

	[Doc("會話存儲；`/clear` 要讀當前會話的工作目錄、`/model` 要更新中繼資料。")]
	public ISessionStore? Store { get; set; }

	[Doc("壓縮器；`/compact` 用它無視閾值立即壓縮。")]
	public ICompactor? Compactor { get; set; }

	[Doc("""
	讀取權限模式的可替換入口；null 表示直接讀 `AppCfg`。
	*為何留這個洞*: 單元測試不該碰真實配置檔；正式路徑仍走 `AppCfg`。
	""")]
	public Func<str>? ReadPermCfg { get; set; }

	[Doc("寫入權限模式的可替換入口；null 表示寫 `AppCfg` 並保存。")]
	public Action<str>? WritePermCfg { get; set; }

	[Doc("服務是否就緒。")]
	public partial bool IsReady { get; }

	[Doc("消息流。用戶、助手、工具、錯誤、提示都依發生順序放在這裡。")]
	public ObservableCollection<VmChatItem> Items { get; } = [];

	[Doc("軌跡：每一條事件投影成「時間、種類、摘要、詳情」，供軌跡頁使用。")]
	public ObservableCollection<VmTrailItem> Trail { get; } = [];

	[Doc("當前會話 id；空串表示尚未選擇會話。")]
	public str SessionId {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("輸入框內容；綁定雙向。")]
	public str InputText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(CanSend));
			}
		}
	} = "";

	[Doc("對話區底部的狀態文字。")]
	public str StatusText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("尚未選擇會話");

	[Doc("本步用量的說明文字；沒有用量時為空。")]
	public str UsageText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(HasUsage));
			}
		}
	} = "";

	[Doc("是否有用量可顯示。")]
	public partial bool HasUsage { get; }

	[Doc("權限按鈕的顯示文字；切換後要通知。")]
	public partial str PermDisplay { get; }

	[Doc("是否有一輪正在跑。")]
	public bool IsRunning {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(CanSend));
				OnPropertyChanged(nameof(CanStop));
				OnPropertyChanged(nameof(CanRegenerate));
			}
		}
	}

	[Doc("可選的模型清單；來自 `KeysAppCfg.Models`。")]
	public ObservableCollection<ModelEntry> Models { get; } = [];

	[Doc("當前選中的模型；切換時寫回會話中繼資料。")]
	public ModelEntry? SelectedModel {
		get;
		set {
			if (SetProperty(ref field, value) && IsInited && value is not null) {
				Fire(UpdateModelAsync(value.Id, default));
			}
		}
	}

	[Doc("是否有可選模型；為 false 時顯示「未配置模型」。")]
	public bool HasModels => Models.Count > 0;

	[Doc("依配置與當前會話載入模型清單與選中項。")]
	public partial Task<nil> LoadModelsAsync(CT Ct);

	private partial Task<nil> UpdateModelAsync(str ModelId, CT Ct);

	[Doc("輸入中的 / 或 @ 提示；沒有提示時為空。")]
	public partial str InputHint { get; }

	[Doc("是否顯示輸入提示。")]
	public partial bool HasInputHint { get; }

	[Doc("是否可以發送：不在執行中，且輸入框或待送圖片至少有一項。")]
	public partial bool CanSend { get; }

	[Doc("是否可以停止：只有執行中才能按。")]
	public partial bool CanStop { get; }

	[Doc("是否可以重新生成：不在執行中，且之前送出過用戶訊息。")]
	public partial bool CanRegenerate { get; }

	[Doc("最後一條用戶訊息；重新生成與狀態顯示都用它。")]
	public str LastUserText {
		get;
		set {
			if (SetProperty(ref field, value)) {
				OnPropertyChanged(nameof(CanRegenerate));
			}
		}
	} = "";

	[Doc("本會話最新的待辦清單；由最後一條 Todo 事件覆蓋。唯讀。")]
	public ObservableCollection<VmChatTodoItem> Todos { get; } = [];

	[Doc("是否有待辦可顯示。")]
	public partial bool HasTodos { get; }

	[Doc("待辦區是否展開；預設展開，讓模型剛寫的清單立刻看得到。")]
	public bool TodoExpanded {
		get;
		set { SetProperty(ref field, value); }
	} = true;

	[Doc("待辦區的標題，例如「待辦 1/3」。")]
	public partial str TodoTitle { get; }

	[Doc("待送出的圖片；送出後清空。")]
	public IList<ImgIn> PendingImages { get; } = [];

	[Doc("是否有待送圖片。")]
	public partial bool HasImages { get; }

	[Doc("待送圖片的說明文字。")]
	public partial str ImageSummary { get; }

	[Doc($$"""
	把一段動作排到 UI 線程。
	*為何用委託而不是直接叫 Dispatcher*: 測試與無界面預覽裡沒有跑 Avalonia 的消息迴圈，
	直接呼叫 Dispatcher 會永遠等不到執行；委託可以留空，留空時就地執行。
	""")]
	public Action<Action>? PostToUi { get; set; }

	[Doc("查詢當前是否已在 UI 線程；為 null 時視為「就地執行即可」。")]
	public Func<bool>? IsOnUi { get; set; }

	[Doc("消息流變動的通知；視圖用它把清單滾到最新一項。")]
	public Action? ItemsChanged { get; set; }

	[Doc("""
	重新生成後切到新會話的通知；主窗體可用它同步左側清單的選中項。
	*為何是回調而不是事件*: 主窗體是視圖層，Vm 不引用它；由視圖自己接線。
	""")]
	public Action<str>? SessionSwitched { get; set; }

	[Doc("當前會話的跟隨取消源；切換會話時取消它，舊的跟隨串流才會結束。")]
	CancellationTokenSource? _FollowCts;

	[Doc("當前輪的取消源；`Stop` 同時取消它與向會話服務發 Cancel，兩條路都斷得乾淨。")]
	CancellationTokenSource? _TurnCts;

	[Doc("當前輪屬於哪個會話；切換會話後，`Stop` 不該去停別的會話的輪次。")]
	str _TurnSessId = "";

	[Doc("正在串流的助手氣泡；沒有串流時為 null。")]
	VmChatAssistantItem? _Streaming;

	[Doc("工具調用 id → 卡片；工具結果靠它找回卡片。")]
	readonly Dictionary<str, VmChatToolItem> _ToolCards = new();

	[Doc("已套用過的事件 id；跟隨與接收端兩條來源會送同一批事件，靠它去重。")]
	readonly HashSet<str> _Seen = new();

	[Doc("""
	已套用事件的 id，按日誌順序。
	*為何要留順序*: 重新生成需要「最後一條用戶訊息之前」那個事件 id，才能分叉出不含它的新會話。
	""")]
	readonly List<str> _AppliedIds = [];

	[Doc("最後一條用戶訊息在 _AppliedIds 中的下標；-1 表示還沒有。")]
	i32 _LastUserIdx = -1;

	[Doc("保護消息流與待辦清單的改動；測試裡多條來源就地執行時也要串行化。")]
	readonly object _UiLock = new();

	[Doc("切換到指定會話；由主視圖在選擇會話時呼叫。")]
	public partial void OpenSession(str SessId);

	[Doc("切換待辦區的展開狀態。")]
	public partial void ToggleTodo();

	[Doc("用一條 Todo 事件的 JSON 覆蓋待辦清單。")]
	public partial void ApplyTodos(str? TodoJson);

	[Doc("發送輸入框內容（同步入口，給按鈕與 Enter 用）。")]
	public partial void Send();

	[Doc("停止當前輪（同步入口）。")]
	public partial void Stop();

	[Doc("重新生成最後一條回覆（同步入口）。")]
	public partial void Regenerate();

	[Doc("""
	告知使用者「訊息已放回輸入框」。

	*為何要有這個方法*: 編輯重發要先把會話截斷到該訊息之前, 再重送;
	截斷能力(引擎的 `Rewind`)還沒接上時, 至少讓使用者知道文字已帶回輸入框,
	而不是按了編輯卻毫無反應。
	""")]
	public partial void NotifyEditLoaded();

	[Doc("""
	展開或收起一整輪的過程行。

	#Prm[Item][該輪的過程摘要行；它的 `TurnStartId` 決定要切換哪些工具行。]
	""")]
	public partial void ToggleProcess(VmChatProcessItem Item);

	[Doc("把事件時間戳轉成 HH:mm。")]
	private static partial str MkTime(i64 UnixMs);

	[Doc("進入某一條用戶訊息的就地編輯模式；同時只能編輯一條。")]
	public partial void BeginEdit(VmChatUserItem Item);

	[Doc("取消就地編輯，恢復原本顯示。")]
	public partial void CancelEdit(VmChatUserItem Item);

	[Doc("儲存編輯：截斷該輪並用新文字重新送出。")]
	public partial void CommitEdit(VmChatUserItem Item);

	[Doc("編輯重發的異步本體；實現在 .Impl.cs。")]
	private partial Task<nil> CommitEditAsync(str TurnStartId, str Text, CT Ct);

	[Doc("""
	刪除一整輪; 用該輪 `TurnStart` 的事件 id 定位。
	#Prm[TurnStartId][該輪的 TurnStart 事件 id。]
	""")]
	public partial void DeleteTurnOf(str TurnStartId);

	[Doc("刪除整輪的異步本體；實現在 .Impl.cs。")]
	private partial Task<nil> DeleteTurnAsync(str TurnStartId, CT Ct);

	[Doc("加入一張待送圖片；由視圖的選檔或貼上轉換而來。")]
	public partial void AddImage(ImgIn Image);

	[Doc("清空待送圖片。")]
	public partial void ClearImages();

	[Doc("把一條例外或失敗訊息顯示成錯誤氣泡。")]
	public partial void ReportErr(str Message);

	[Doc("把一句系統提示顯示成提示氣泡。")]
	public partial void AddInfo(str Text);

	[Doc($$"""
	執行一條已解析的斜線命令。
	#Prm[{{nameof(Cmd)}}][解析結果；種類不為 None。]
	""")]
	public partial Task<nil> RunSlashAsync(SlashCmd Cmd, CT Ct);

	[Doc("`/clear`：開一個同工作目錄、同模型的新會話並切過去。")]
	public partial Task<nil> RunClearAsync(CT Ct);

	[Doc("`/compact`：立即壓縮；結果以提示氣泡回報。")]
	public partial Task<nil> RunCompactAsync(CT Ct);

	[Doc("`/model [名稱]`：沒有參數時顯示當前模型，有參數時寫回會話中繼資料。")]
	public partial Task<nil> RunModelAsync(str Arg, CT Ct);

	[Doc("`/perm [full|readonly]`：沒有參數時顯示當前權限，有參數時寫入配置並保存。")]
	public partial Task<nil> RunPermAsync(str Arg, CT Ct);

	[Doc("讀取當前的權限模式字串；可被 `ReadPermCfg` 替換。")]
	public partial str CfgPermRead();

	[Doc("把權限模式寫回配置並保存；失敗只留訊息，不影響其他功能。")]
	public partial Task<nil> SavePermAsync(CT Ct);

	[Doc($$"""
	把配置裡的權限字串轉成可讀文字。
	#Prm[{{nameof(Value)}}][配置值：`full` 或 `readonly`。]
	#Rtn[「完全」或「只讀」。]
	""")]
	private static partial str PermText(str Value);

	[Doc($$"""
	發送一輪；測試與內部命令都走這一個。
	#Prm[{{nameof(Text)}}][要送的用戶文字；null 表示用輸入框內容。]
	#Prm[{{nameof(Ct)}}][外部取消。]
	""")]
	public partial Task<nil> SendAsync(str? Text, CT Ct);

	[Doc("重新生成：把最後一條用戶文字再送一次。")]
	public partial Task<nil> RegenerateAsync(CT Ct);

	[Doc("跟隨會話事件；由 `OpenSession` 啟動，切換會話時取消。")]
	public partial Task<nil> FollowAsync(str SessId, CT Ct);

	[Doc($$"""
	把一條已提交事件套用到消息流；接收端與跟隨兩條來源都會呼叫，靠事件 id 去重。
	#Prm[{{nameof(Ev)}}][已提交事件。]
	""")]
	public partial void ApplyEv(SessEv Ev);

	[Doc("先把動作排到 UI 線程；已在那裡或沒有調度器時就地執行。")]
	public partial void RunOnUi(Action Act);

	[Doc("助手回覆開始串流：建立（或準備好）一個助手氣泡。")]
	public partial void OnAssistantStart();

	[Doc("追加正文增量到當前助手氣泡。")]
	public partial void OnAssistantText(str Delta);

	[Doc("追加思考增量到當前助手氣泡。")]
	public partial void OnAssistantThinking(str Delta);

	[Doc("助手回覆串流結束。")]
	public partial void OnAssistantEnd();

	[Doc("停止原因的字串轉成人能讀的狀態文字。")]
	public static partial str StopText(str? StopReason);
}
