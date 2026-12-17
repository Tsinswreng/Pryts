namespace Pryts.Core.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
工具經引擎寫入會話事件的門面（審查功-2／擴-1）。

*為何工具不能直連存儲*: 直連只會「寫」，不會「廣播」——Follow 訂閱者與本輪接收端
都收不到，待辦面板輪內不更新正是這樣來的。追加即廣播的三步（存儲追加 → Hub 廣播 →
通知接收端）收斂在引擎一處，工具經此門面寫入就自動齊全。
""")]
public interface IToolEvWriter{
	[Doc($$"""
	寫入一條本會話的事件：追加進日誌、廣播給跟隨者、再通知本輪接收端。
	工具不該用它寫 ToolCall／ToolResult——那兩種由引擎在工具批次的頭尾統一寫。
	""")]
	Task WriteEv(SessEv Ev, CT Ct);
}

[Doc("""
工具執行時拿得到的上下文。

*不放 DI 容器*: 工具需要甚麼就顯式加進來, 免得工具隨意取服務、把依賴關係藏起來。
""")]
public interface IToolCtx{
	[Doc("本次調用所屬的會話 id。")]
	str SessId {get;}
	[Doc("本次調用所屬的工作目錄絕對路徑。")]
	str Cwd {get;}
	[Doc("當前的權限模式。有副作用的工具必須自己檢查。")]
	Pryts.Core.Agent.EPermMode Perm {get;}
	[Doc($$"""
	經引擎的事件寫入門面; 默認 null＝這個上下文沒接門面（舊實現與部分測試樁）。
	工具對 null 的處理按自身語義決定：狀態性寫入可降級到注入的存儲（如待辦），
	通知性寫入寧可跳過也不該旁路直連——旁路正是它要消除的。
	""")]
	IToolEvWriter? EvWriter {get => null;}
}

[Doc("""
一個模型可調用的工具。

*聲明與執行分離*: {{nameof(Def)}} 是給模型看的靜態聲明, {{nameof(Run)}} 是真正的執行。
*失敗不拋*: 可預期的失敗(參數錯、檔案不存在、命令非零退出)一律包成 {{nameof(ToolOut)}} 回填,
只有程式缺陷才拋。
""")]
public interface ITool{
	[Doc("工具的靜態聲明。")]
	ToolDef Def {get;}

	[Doc($$"""
	執行一次調用。
	#Prm[{{nameof(Call)}}][模型給的調用, 含原始 JSON 參數。]
	#Prm[{{nameof(Ctx)}}][本次調用的上下文。]
	#Rtn[要回填給模型的結果。]
	""")]
	Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}

[Doc("工具註冊表。按名查找, 並提供給提示詞組裝用的聲明清單。")]
public interface IToolRegistry{
	[Doc("全部已註冊的工具。")]
	IList<ITool> All {get;}

	[Doc($$"""
	工具集的版本號（審查效-12）。

	*用途*: 引擎與接入層按它快取「工具聲明清單」乃至其序列化結果——
	工具集合不變時不必每步重建。
	*契約*: 工具集合一旦可見地變化（增刪或聲明內容變了）, 版本必須不同;
	構造後不可變的註冊表可以恆返回同一個值（默認 0 即此語義）。
	可變註冊表必須在每次變更時遞增, 否則快取會默默給出過期聲明。
	""")]
	i64 Version {get => 0;}

	[Doc("按名查找; 找不到回 null。")]
	ITool? Find(str Name);
}
