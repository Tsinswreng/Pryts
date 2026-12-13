namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("本分片測 `{{nameof(AcpToolKinds)}}`。")]
public partial class TestAcpToolKinds {
	[Doc("掛上用例。")]
	public partial void RegisterFromToolName();

	[Doc("常見工具名各自落到正確分類。")]
	public partial Task<obj?> FromToolName_CommonNames(obj? O);

	[Doc("三字關鍵詞不會被無關單字誤中(例如 truncate 不是 execute)。")]
	public partial Task<obj?> FromToolName_ShortKeywordTrap(obj? O);

	[Doc("空名字與陌生名字歸 other, 不亂猜。")]
	public partial Task<obj?> FromToolName_Unknown(obj? O);

	[Doc("每個分類都有對應的協議字串。")]
	public partial Task<obj?> ToWire_AllKinds(obj? O);
}
