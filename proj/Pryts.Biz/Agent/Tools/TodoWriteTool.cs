namespace Pryts.Biz.Agent.Tools;

using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;
using Tsinswreng.CsCore;

[Doc($$"""
待辦清單工具（{{nameof(ToolNames.TodoWrite)}}）。

*語義是覆蓋*：每次呼叫都把整份清單寫進一條 `Todo` 事件；模型不必記住上一版，
只給最新的完整清單即可。空陣列表示清空。

*為何也記 `Text`*：日誌檢視與投影要能直接讀出人類可讀的摘要，
不必每次都去解 `TodoJson`。

*權限*：只讀模式仍放行——待辦是會話內的記錄，不是檔案或命令的副作用。
""")]
public partial class TodoWriteTool : ITool {
	[Doc("一條待辦。")]
	public class TodoItem {
		[Doc("項目文字。")]
		public str Text {get;set;} = "";

		[Doc("是否已完成。")]
		public bool Done {get;set;}
	}

	[Doc($$"""
	會話存儲; 僅作 {{nameof(Pryts.Core.Tools.IToolCtx.EvWriter)}} 缺席時的降級通道（舊測試樁）。
	新裝配下工具經引擎的事件門面寫入——「追加即廣播」由引擎保證（審查功-2）。
	""")
	]
	public ISessionStore? Store {get;set;}

	[Doc("構造子；存儲由容器注入，可為 null。")]
	public partial TodoWriteTool(ISessionStore? Store);

	[Doc("工具的靜態聲明。")]
	public ToolDef Def {get;} = new() {
		Name = ToolNames.TodoWrite,
		Description = """
			Replace this session's todo list. `todos` is the complete new list; each item is an object with `text` (required, non-empty) and either `done` (boolean, default false) or `status` (`pending`, `in_progress` or `completed`). An empty array clears the list. The tool appends one `Todo` session event containing the full list as JSON plus a human-readable summary, and returns that summary. Repeated calls overwrite the previous list; no partial updates. Allowed in read-only mode. Returns an error when no session store is registered.
			""",
		ParamsSchemaJson = """
			{
			  "type": "object",
			  "properties": {
			    "todos": {
			      "type": "array",
			      "description": "The complete todo list. Empty array clears it.",
			      "items": {
			        "type": "object",
			        "properties": {
			          "text": { "type": "string", "description": "Todo text; must not be empty." },
			          "done": { "type": "boolean", "description": "Whether the item is completed. Defaults to false." },
			          "status": { "type": "string", "enum": ["pending", "in_progress", "completed"], "description": "Alternative to `done`; `completed` means done." }
			        },
			        "required": ["text"]
			      }
			    }
			  },
			  "required": ["todos"]
			}
			""",
	};

	[Doc("執行一次覆蓋。")]
	public partial Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct);
}
