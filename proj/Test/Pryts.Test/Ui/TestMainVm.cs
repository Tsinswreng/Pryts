namespace Pryts.Test.Ui;

using Tsinswreng.CsTreeTest;

[Doc("""
本文件只測主窗體與會話清單的 ViewModel，且只有聲明；實現見 `TestMainVm.Impl.cs`。
""")]
public partial class TestUi {
	[Doc("把本分片的用例掛到測試類的節點上。")]
	public partial void RegisterMainVm();

	[Doc("載入會話清單要填入集合、選中第一個，並發出通知。")]
	public partial Task<nil> MainVm_Load_PopulatesAndSelectsFirst(obj? O);

	[Doc("新建會話要建立、重讀清單並選中新建的那一個。")]
	public partial Task<nil> MainVm_NewSession_AddsAndSelects(obj? O);

	[Doc("服務未註冊時要顯示「未就緒」而不是崩潰。")]
	public partial Task<nil> MainVm_NotReady_ShowsNotReady(obj? O);

	[Doc("切換權限要翻轉狀態並更新顯示文字。")]
	public partial Task<nil> MainVm_TogglePerm_UpdatesText(obj? O);

	[Doc("程式化選中會話不該觸發開啟回呼；使用者選中才觸發。")]
	public partial Task<nil> SessionList_SelectSilently_DoesNotOpen(obj? O);

	[Doc("對話區切到新會話時，主窗體要同步選中項且不重複開對話區。")]
	public partial Task<nil> MainVm_OnSessionSwitched_UpdatesSelection(obj? O);

	[Doc("清單按 id 選中；找不到時要要求重新載入。")]
	public partial Task<nil> SessionList_SelectById_ReloadsWhenMissing(obj? O);

	[Doc("刪除當前會話要二次確認、移除並通知主窗體。")]
	public partial Task<nil> SessionList_Delete_CurrentNotifies(obj? O);

	[Doc("刪除非當前會話只要重讀清單。")]
	public partial Task<nil> SessionList_Delete_NonCurrentReloads(obj? O);

	[Doc("刪除當前會話後主窗體要選中下一個並切換對話區。")]
	public partial Task<nil> MainVm_DeleteCurrent_SelectsNext(obj? O);

	[Doc("模型下拉顯示 Name，但選中值與送出的模型 id 必須是 Id。")]
	public partial Task<nil> MainVm_ModelNameAndId_UsesId(obj? O);

}
