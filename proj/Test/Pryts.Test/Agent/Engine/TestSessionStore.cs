using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 本文件只測 SvcSessionStore 這一個被測對象；聲明在本檔，實現在 TestSessionStore.Impl.cs。
public partial class TestAgentEngine {
	public partial void RegisterSessionStore();

	[Doc("建立會話後，用另一個存儲實例讀回：事件順序與中繼資料都還在。")]
	public partial Task<nil> Store_CreateThenRead_RoundTrip(obj? O);

	[Doc("列表按最近活動倒序：最後被追加事件的會話排最前。")]
	public partial Task<nil> Store_List_OrderedByUpdatedAtDesc(obj? O);

	[Doc("附件寫進會話目錄、事件只記相對引用；按引用讀回的內容與原始一致。")]
	public partial Task<nil> Store_Attachments_RoundTrip(obj? O);

	[Doc("日誌最後一行的殘行不會讓整份歷史打不開：讀到殘行處停止，前面照樣讀出。")]
	public partial Task<nil> Store_Read_StopsAtTornTail(obj? O);

	[Doc("刪除會話：目錄（含附件與溢出目錄）整個消失，List／Get 立刻看不到。")]
	public partial Task<nil> Store_Delete_RemovesEverything(obj? O);

	[Doc("刪除非 ULID 的 id 一律被拒，且不會動到任何目錄。")]
	public partial Task<nil> Store_Delete_RejectsNonUlid(obj? O);

	[Doc("重複刪除是空操作（冪等）；不存在時要不要報錯的語義寫在實現註釋裡。")]
	public partial Task<nil> Store_Delete_MissingIsNoop(obj? O);
}
