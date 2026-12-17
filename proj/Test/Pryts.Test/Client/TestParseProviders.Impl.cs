using Pryts.Client.Infra.Cfg;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Client;

// 實現文件: Providers JSON 的解析。
public partial class TestModelProviders{
	public partial void RegisterParseProviders(){
		this.AddTestCase(nameof(Providers_Parse_TwoProviders_ModelsAttached), Providers_Parse_TwoProviders_ModelsAttached!);
		this.AddTestCase(nameof(Providers_Capability_Defaults_ToolsTrueOthersFalse), Providers_Capability_Defaults_ToolsTrueOthersFalse!);
		this.AddTestCase(nameof(Providers_BadShape_WarnsAndFallsBack), Providers_BadShape_WarnsAndFallsBack!);
	}

	// 兩個供應商、各自帶模型與回退窗口: 名稱回填、清單掛對、窗口三級回退。
	public partial async Task<nil> Providers_Parse_TwoProviders_ModelsAttached(obj? O){
		var T = Assert.IsTrue;
		var Json = """
		{
		  "deepseek": {
		    "baseUrl": "https://api.deepseek.com/",
		    "apiKey": "sk-a",
		    "defaultContextWindow": 128000,
		    "models": [ { "id": "chat" }, { "id": "reasoner", "contextWindow": 64000 } ]
		  },
		  "local": {
		    "baseUrl": "http://127.0.0.1:8000",
		    "models": [ { "id": "qwen" } ]
		  }
		}
		""";
		var Ps = ModelCatalog.ParseProviders(Json);
		T(Ps.Count == 2, $"應有兩個供應商, 實際 {Ps.Count}");
		T(Ps[0].Name == "deepseek" && Ps[1].Name == "local", "供應商名應按 JSON 順序回填");
		T(Ps[0].BaseUrl == "https://api.deepseek.com/", "baseUrl 原樣保留(去斜線在 Resolve)");
		T(Ps[0].Models.Count == 2 && Ps[0].Models[1].ContextWindow == 64000, "模型應掛在所屬供應商下");
		T(Ps[0].Models[0].Provider == "deepseek", "條目的 Provider 應回填供應商名");
		// 窗口回退: 條目沒寫 → 供應商的 128000; local 兩級都沒寫 → 解析時仍是 0, 由 Resolve 走全局。
		T(Ps[0].Models[0].ContextWindow == 0, "條目未聲明窗口時解析層保持 0(回退在 Resolve)");
		return NIL;
	}

	// 能力三項的默認: Tools=true、Images=false、Thinking=false(欠聲明不支援)。
	public partial async Task<nil> Providers_Capability_Defaults_ToolsTrueOthersFalse(obj? O){
		var T = Assert.IsTrue;
		var Json = """
		{ "p": { "baseUrl": "https://x", "models": [
		  { "id": "bare" },
		  { "id": "declared", "supportsTools": false, "supportsImages": true, "supportsThinking": true }
		] } }
		""";
		var Ps = ModelCatalog.ParseProviders(Json);
		var Bare = Ps[0].Models[0];
		T(Bare.SupportsTools && !Bare.SupportsImages && !Bare.SupportsThinking, "欠聲明應爲 真/假/假");
		var Declared = Ps[0].Models[1];
		T(!Declared.SupportsTools && Declared.SupportsImages && Declared.SupportsThinking, "顯式聲明應覆蓋默認");
		return NIL;
	}

	// 壞 JSON/根不是對象/無 baseUrl: 記警告回空清單, 觸發兼容層, 不拋。
	public partial async Task<nil> Providers_BadShape_WarnsAndFallsBack(obj? O){
		var T = Assert.IsTrue;
		T(ModelCatalog.ParseProviders("").Count == 0, "空串應回空清單");
		T(ModelCatalog.ParseProviders("[1,2]").Count == 0, "根不是對象應回空清單");
		T(ModelCatalog.ParseProviders("""{"a": 42}""").Count == 0, "非對象條目應跳過");
		T(ModelCatalog.ParseProviders("""{"nohost": {"apiKey": "k"}}""").Count == 0, "無 baseUrl 的供應商應整個跳過");
		return NIL;
	}
}
