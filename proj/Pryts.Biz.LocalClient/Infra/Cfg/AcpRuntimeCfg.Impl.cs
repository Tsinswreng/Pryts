//Impl: 聲明見 AcpRuntimeCfg.cs。
namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Biz.Agent.Acp;
using Pryts.Client.Infra.Cfg;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

public static partial class AcpRuntimeCfg {

	public static partial AcpServerCfg Mk(ICfgReader Cfg){
		// 1: 模型目錄。兼容攤平: Providers 配置了用供應商清單, 否則攤舊全局 Models。
		var Ctx = ModelCatalog.Load(Cfg);
		var All = ModelCatalog.Flatten(Ctx);

		// 2: 公布給客戶端的模型清單。ACP 的 config option 只認模型引用字串,
		//    多供應商下用 `供應商/id` 保證唯一; 條目本來就是這形式時不重複拼。
		var Options = new List<str>(All.Count);
		foreach(var M in All){
			Options.Add(
				M.Provider.Length > 0 && !M.Id.Contains('/', StringComparison.Ordinal)
					? $"{M.Provider}/{M.Id}"
					: M.Id
			);
		}

		// 3: 當前模型。不在清單時附加保留——它可能是會話正在用的有效模型,
		//    客戶端把它顯示成「未知」比少一項更誤導。與 UI 下拉同一規則。
		var Cur = Cfg.Get(KeysAppCfg.Model);
		if(!str.IsNullOrWhiteSpace(Cur)){
			var CurRef = ResolveRef(All, Cur);
			if(!Options.Contains(CurRef, StringComparer.Ordinal)){
				Options.Add(CurRef);
			}
		}

		// 4: 上下文窗口走全局鍵; 這是全應用唯一出處, 這裏只做傳遞。
		return new AcpServerCfg{
			DefaultModel = str.IsNullOrWhiteSpace(Cur) ? null : Cur,
			ModelOptions = Options,
			ContextWindowTokens = Cfg.Get(KeysAppCfg.ContextWindow),
		};
	}

	public static partial AcpServerCfg MkFromAppCfg(){
		return Mk(AppCfg.Inst);
	}

	[Doc("""
	把「當前模型」對齊成清單同款的引用形式, 附加保留時才比得出是否已在清單。

	純 id 且某供應商確有它時, 用該供應商的 `供應商/id` 形式(與清單一致);
	查不到就原樣——它可能是直填的供應商模型名, 原樣正是它的引用。
	""")]
	static str ResolveRef(IList<ModelEntry> All, str Cur){
		if(Cur.Contains('/', StringComparison.Ordinal)){
			return Cur;
		}
		// 跨供應商唯一命中才轉換; 多命中時引用本就有歧義, 原樣保留讓使用者看見原詞。
		var Hits = new List<str>();
		foreach(var M in All){
			if(M.Id == Cur && M.Provider.Length > 0){
				Hits.Add($"{M.Provider}/{M.Id}");
			}
		}
		return Hits.Count == 1 ? Hits[0] : Cur;
	}
}
