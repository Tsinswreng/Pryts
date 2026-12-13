namespace Pryts.Test.Agent.Acp;

using Pryts.Biz.Agent.Acp;
using Tsinswreng.CsTreeTest;

[Doc("{{nameof(TestAcpToolKinds)}} 的實現。")]
public partial class TestAcpToolKinds {
	public partial void RegisterFromToolName() {
		this.AddTestCase(nameof(FromToolName_CommonNames), FromToolName_CommonNames!);
		this.AddTestCase(nameof(FromToolName_ShortKeywordTrap), FromToolName_ShortKeywordTrap!);
		this.AddTestCase(nameof(FromToolName_Unknown), FromToolName_Unknown!);
		this.AddTestCase(nameof(ToWire_AllKinds), ToWire_AllKinds!);
	}

	public partial Task<obj?> FromToolName_CommonNames(obj? O) {
		var T = Assert.IsTrue;
		// 1: 逐個常見命名驗一次; 底線、駝峰、前綴三種寫法都要命中。
		T(AcpToolKinds.FromToolName("read_file") == EAcpToolKind.Read, "read_file is read");
		T(AcpToolKinds.FromToolName("ReadFile") == EAcpToolKind.Read, "camel case is understood");
		T(AcpToolKinds.FromToolName("fs.read") == EAcpToolKind.Read, "dotted names are understood");
		T(AcpToolKinds.FromToolName("write_file") == EAcpToolKind.Edit, "write_file is edit");
		T(AcpToolKinds.FromToolName("apply_patch") == EAcpToolKind.Edit, "apply_patch is edit");
		T(AcpToolKinds.FromToolName("delete_file") == EAcpToolKind.Delete, "delete_file is delete");
		T(AcpToolKinds.FromToolName("rename") == EAcpToolKind.Move, "rename is move");
		T(AcpToolKinds.FromToolName("grep") == EAcpToolKind.Search, "grep is search");
		T(AcpToolKinds.FromToolName("web_search") == EAcpToolKind.Search, "web_search is search");
		T(AcpToolKinds.FromToolName("bash") == EAcpToolKind.Execute, "bash is execute");
		T(AcpToolKinds.FromToolName("fetch_url") == EAcpToolKind.Fetch, "fetch_url is fetch");
		T(AcpToolKinds.FromToolName("think") == EAcpToolKind.Think, "think is think");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> FromToolName_ShortKeywordTrap(obj? O) {
		var T = Assert.IsTrue;
		// 1: `truncate` 含 `run`, 但三字關鍵詞只做相等／前綴比對, 故應命中 edit(它的詞表有 truncate)。
		T(AcpToolKinds.FromToolName("truncate") == EAcpToolKind.Edit, "truncate is edit, not execute");
		// 2: `category` 含 `cat`, `webhook` 含 `web`; 都不該被誤判。
		T(AcpToolKinds.FromToolName("category") == EAcpToolKind.Other, "category is not read");
		T(AcpToolKinds.FromToolName("webhook") == EAcpToolKind.Other, "webhook is not fetch");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> FromToolName_Unknown(obj? O) {
		var T = Assert.IsTrue;
		// 1: 認不出來就誠實回 other, 不硬塞一個看起來合理的分類。
		T(AcpToolKinds.FromToolName(null) == EAcpToolKind.Other, "null is other");
		T(AcpToolKinds.FromToolName("") == EAcpToolKind.Other, "empty is other");
		T(AcpToolKinds.FromToolName("zorp") == EAcpToolKind.Other, "an unknown name is other");
		return Task.FromResult<obj?>(NIL);
	}

	public partial Task<obj?> ToWire_AllKinds(obj? O) {
		var T = Assert.IsTrue;
		// 1: 協議的取值就這九個; 少一個或多一個客戶端都認不得。
		T(AcpToolKinds.ToWire(EAcpToolKind.Read) == "read", "read");
		T(AcpToolKinds.ToWire(EAcpToolKind.Edit) == "edit", "edit");
		T(AcpToolKinds.ToWire(EAcpToolKind.Delete) == "delete", "delete");
		T(AcpToolKinds.ToWire(EAcpToolKind.Move) == "move", "move");
		T(AcpToolKinds.ToWire(EAcpToolKind.Search) == "search", "search");
		T(AcpToolKinds.ToWire(EAcpToolKind.Execute) == "execute", "execute");
		T(AcpToolKinds.ToWire(EAcpToolKind.Think) == "think", "think");
		T(AcpToolKinds.ToWire(EAcpToolKind.Fetch) == "fetch", "fetch");
		T(AcpToolKinds.ToWire(EAcpToolKind.Other) == "other", "other");
		return Task.FromResult<obj?>(NIL);
	}
}
