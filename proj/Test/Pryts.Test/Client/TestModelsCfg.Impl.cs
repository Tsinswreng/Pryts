//Impl: 聲明見 TestModelsCfg.cs。
namespace Pryts.Test.Client;

using Pryts.Client.Infra.Cfg;
using Tsinswreng.CsTreeTest;

public partial class TestModelsCfg{
	public partial async Task<nil> Models_Empty_NoEntries(obj? O){
		var T = Assert.IsTrue;
		T(ModelCatalog.Parse("").Count == 0, "空字串應回空清單");
		T(ModelCatalog.Parse("[]").Count == 0, "空陣列應回空清單");
		return NIL;
	}

	public partial async Task<nil> Models_ParsesEntries(obj? O){
		var T = Assert.IsTrue;
		var List = ModelCatalog.Parse("""
			[{"id":"deepseek-v4.1-flash-1017","name":"Flash"},{"id":"other-model"}]
			""");

		T(List.Count == 2, $"應解析兩項，實際 {List.Count}");
		T(List[0].Id == "deepseek-v4.1-flash-1017", $"id 錯：{List[0].Id}");
		T(List[0].Name == "Flash", $"name 錯：{List[0].Name}");
		T(List[1].Name.Length == 0, "沒給 name 時應為空串");
		return NIL;
	}

	public partial async Task<nil> Models_BrokenJson_Empty(obj? O){
		var T = Assert.IsTrue;
		T(ModelCatalog.Parse("[{").Count == 0, "壞 JSON 應回空清單");
		return NIL;
	}

	public partial async Task<nil> Models_MissingId_Skipped(obj? O){
		var T = Assert.IsTrue;
		var List = ModelCatalog.Parse("""[{"name":"無 id"},{"id":"ok"},42]""");
		T(List.Count == 1, $"只該留下有 id 的物件，實際 {List.Count}");
		T(List[0].Id == "ok", $"留下的應是有 id 的那項，實際 {List[0].Id}");
		return NIL;
	}

	public partial async Task<nil> Models_NotArray_Empty(obj? O){
		var T = Assert.IsTrue;
		T(ModelCatalog.Parse("""{"id":"x"}""").Count == 0, "根不是陣列應回空清單");
		return NIL;
	}
}
