namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
ACP 與 JSON-RPC 2.0 線上的欄位名常量。

*為何集中在一處*: 這些名字是對外協議的一部分, 散在十幾處字串字面量裡,
改一個漏一個就是「客戶端某個欄位忽然不見了」這類難查的問題。
本類只放「讀寫兩邊都會用到、且一個字都不能錯」的名字, 不放業務語義。

#See[ACP v1 schema](https://agentclientprotocol.com/protocol)
""")]
public static class AcpWire {
	[Doc("JSON-RPC 版本鍵; 值固定為 2.0。")]
	public const str Jsonrpc = "jsonrpc";
	[Doc("JSON-RPC 協議版本值。")]
	public const str JsonrpcVersion = "2.0";

	[Doc("請求／回應的關聯 id。回回應時按原樣抄回。")]
	public const str Id = "id";
	[Doc("方法名。")]
	public const str Method = "method";
	[Doc("方法參數。")]
	public const str Params = "params";
	[Doc("成功回應的載荷。")]
	public const str Result = "result";
	[Doc("失敗回應的載荷。")]
	public const str Error = "error";
	[Doc("錯誤碼, 整數。")]
	public const str Code = "code";
	[Doc("錯誤訊息, 一句話。")]
	public const str Message = "message";
	[Doc("錯誤的附加資料, 可選。")]
	public const str Data = "data";

	[Doc("會話 id; 幾乎每個 session/* 方法的參數與通知都帶。")]
	public const str SessionId = "sessionId";
	[Doc("工作目錄, 絕對路徑。")]
	public const str Cwd = "cwd";
	[Doc("會話標題。")]
	public const str Title = "title";
	[Doc("最近活動時刻, ISO 8601。")]
	public const str UpdatedAt = "updatedAt";
	[Doc("會話清單。")]
	public const str Sessions = "sessions";
	[Doc("分頁游標。")]
	public const str Cursor = "cursor";
	[Doc("下一頁游標; 沒有下一頁就不出現。")]
	public const str NextCursor = "nextCursor";
	[Doc("客戶端要掛的 MCP 伺服器清單。本端不支援, 收到非空即拒。")]
	public const str McpServers = "mcpServers";
	[Doc("附加工作目錄。本端不支援, 收到非空即拒。")]
	public const str AdditionalDirectories = "additionalDirectories";
	[Doc("客戶端要覆蓋的系統提示詞。本端不支援, 收到非空即拒。")]
	public const str SystemPrompt = "systemPrompt";

	[Doc("一輪提示的內容塊清單。")]
	public const str Prompt = "prompt";
	[Doc("會話更新的方法名。")]
	public const str SessionUpdate = "session/update";
	[Doc("更新物件; session/update 通知的 params.update。")]
	public const str Update = "update";
	[Doc("更新種類, 即 update 裡的判別欄位。")]
	public const str SessionUpdateKind = "sessionUpdate";
	[Doc("停止原因。")]
	public const str StopReason = "stopReason";

	[Doc("內容塊的判別欄位。")]
	public const str ContentType = "type";
	[Doc("文字內容。")]
	public const str Text = "text";
	[Doc("圖片或音訊的 Base64。")]
	public const str BlobData = "data";
	[Doc("媒體型別, 例如 image/png。")]
	public const str MimeType = "mimeType";
	[Doc("資源連結的 URI。")]
	public const str Uri = "uri";
	[Doc("資源連結或工具的可讀名。")]
	public const str Name = "name";
	[Doc("內容塊／工具內容的外層包裝。")]
	public const str Content = "content";
	[Doc("訊息 id; 同一次助手回覆的增量共用。")]
	public const str MessageId = "messageId";

	[Doc("工具調用 id。")]
	public const str ToolCallId = "toolCallId";
	[Doc("工具調用的分類, 給客戶端選圖示用。")]
	public const str Kind = "kind";
	[Doc("工具調用狀態。")]
	public const str Status = "status";
	[Doc("工具調用的原始輸入, 任意 JSON。")]
	public const str RawInput = "rawInput";
	[Doc("工具調用的原始輸出, 任意 JSON。")]
	public const str RawOutput = "rawOutput";

	[Doc("已用上下文 token 數。")]
	public const str Used = "used";
	[Doc("上下文窗口總量。")]
	public const str Size = "size";

	[Doc("配置選項清單。")]
	public const str ConfigOptions = "configOptions";
	[Doc("本端唯一公布的配置選項 id: 模型。")]
	public const str ConfigModelId = "model";
	[Doc("要改的配置選項 id。")]
	public const str ConfigId = "configId";
	[Doc("配置選項的新值; 布林選項外層另有 type:boolean。")]
	public const str Value = "value";
	[Doc("配置選項的可選值清單。")]
	public const str Options = "options";
	[Doc("配置選項當前值。")]
	public const str CurrentValue = "currentValue";
	[Doc("配置選項的說明; 未配置模型時用它標明原因。")]
	public const str Description = "description";
	[Doc("配置選項型別: select 或 boolean。")]
	public const str ConfigType = "select";
	[Doc("代理商名稱與版本。")]
	public const str AgentInfo = "agentInfo";
	[Doc("協議版本。")]
	public const str ProtocolVersion = "protocolVersion";
	[Doc("代理商能力。")]
	public const str AgentCapabilities = "agentCapabilities";
	[Doc("登入方式清單。")]
	public const str AuthMethods = "authMethods";
	[Doc("版本號字串。")]
	public const str Version = "version";
}
