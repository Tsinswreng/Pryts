namespace Pryts.Core.Llm;

using Tsinswreng.CsCore;

[Doc("一條訊息在模型側的角色。工具結果也以 Tool 角色回填。")]
public enum EMsgRole{
	[Doc("系統提示。")]
	System,
	[Doc("用戶輸入。")]
	User,
	[Doc("模型回覆。")]
	Assistant,
	[Doc("工具結果回填。")]
	Tool,
}

[Doc("串流片段的種類。一次請求的串流由若干片段組成, 以 Done 或 Error 結束。")]
public enum ELlmChunk{
	[Doc("正文增量。")]
	Text,
	[Doc("思考增量。")]
	Thinking,
	[Doc("工具調用參數的增量, 依 ToolIndex 歸屬。")]
	ToolCallDelta,
	[Doc("用量結算, 可能在串流中途出現。")]
	Usage,
	[Doc("正常結束。")]
	Done,
	[Doc("失敗結束。")]
	Error,
}
