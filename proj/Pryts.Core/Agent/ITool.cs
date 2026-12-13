namespace Pryts.Core.Tools;

using Pryts.Core.Llm;
using Tsinswreng.CsCore;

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

	[Doc("按名查找; 找不到回 null。")]
	ITool? Find(str Name);
}
