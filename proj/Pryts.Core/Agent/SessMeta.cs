namespace Pryts.Core.Session;

using Pryts.Core.Infra.Json;
using Tsinswreng.CsCore;

[Doc("會話的中繼資料。列表與恢復只需要它, 不必讀整份日誌。")]
public class SessMeta : IAppSerializable{
	[Doc("會話 id, ULID 字串。")]
	public str Id {get;set;} = "";
	[Doc("工作目錄絕對路徑。工具與提示詞都以它為基準。")]
	public str Cwd {get;set;} = "";
	[Doc("會話標題, 可由首條訊息生成。")]
	public str Title {get;set;} = "";
	[Doc("建立時刻, Unix 毫秒。")]
	public i64 CreatedAt {get;set;}
	[Doc("最近一次活動時刻, Unix 毫秒。")]
	public i64 UpdatedAt {get;set;}
	[Doc("會話級選定的模型; null 表示用預設。")]
	public str? Model {get;set;}
	[Doc("會話級的系統提示覆寫; null 表示用引擎的預設組裝。")]
	public str? SystemPrompt {get;set;}

	[Doc("父會話 id; 子智能體與 fork 出來的會話有值。")]
	public str? ParentId {get;set;}
}
