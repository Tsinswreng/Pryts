namespace Pryts.Core.Session;

using Pryts.Core.Infra.Json;
using Tsinswreng.CsCore;

[Doc("""
一份附件的引用。

*為何事件只記引用不記內容*: 圖片以 Base64 塞進日誌會讓日誌膨脹數十倍,
而且無法給界面直接取用。內容落在會話目錄的 attachments/ 下, 事件只記相對路徑與型別。
*重放*: 投影歷史時由存儲層按 {{nameof(RelPath)}} 讀回內容, 故重放後圖片仍然可用。
""")]
public class AttachmentRef : IAppSerializable{
	[Doc("附件 id, ULID 字串。")]
	public str Id {get;set;} = "";
	[Doc("MIME 型別, 例如 image/png。")]
	public str MediaType {get;set;} = "";
	[Doc("相對會話目錄的路徑, 例如 attachments/01J....png。")]
	public str RelPath {get;set;} = "";
	[Doc("解碼後的大小, 字節。")]
	public i64 SizeBytes {get;set;}
}
