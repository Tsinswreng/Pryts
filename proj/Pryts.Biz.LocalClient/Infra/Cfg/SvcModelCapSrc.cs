namespace Pryts.Biz.LocalClient.Infra.Cfg;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using Tsinswreng.CsCfg;
using Tsinswreng.CsCore;

[Doc($$"""
模型能力查詢來源({{nameof(IModelCapSrc)}})的本地客戶端實現:
把配置域的模型目錄({{nameof(ModelCatalog)}})映射成引擎認識的中立形狀。

*爲何在 LocalClient 而不在 Biz*: 配置門面 AppCfg 與鍵族都在客戶端側,
這一層正是「裝配時把客戶端契約接給引擎」的地方(與 {{nameof(SvcAgentCfgSrc)}} 同居)。

*解析語義*: 與模型接入層同一套三級解析(顯式「供應商/模型id」→跨供應商→
默認供應商透傳), 保證「引擎查到的能力」與「接入層實際送出的 baseUrl/模型」
是同一條解析的結果, 不會出現兩邊各猜各的。
*Find 不到時回 null*: 引擎對未知能力維持現狀(不過濾), 這是契約的約定。
""")]
public partial class SvcModelCapSrc : IModelCapSrc{

	[Doc("配置門面; 每次 Find 重讀快照, 改配置即時生效(與引擎其他配置消費一致)。")]
	public ICfgReader Cfg {get;set;}

	[Doc("建構子; 配置門面不可爲 null。")]
	public SvcModelCapSrc(ICfgReader Cfg){
		this.Cfg = Cfg;
	}

	[Doc($$"""
	按模型名查能力。
	#Prm[{{nameof(Model)}}][模型引用; 語義同接入層(見 {{nameof(ModelCatalog.Resolve)}})。]
	#Rtn[能力聲明; 解析失敗(未配任何供應商、顯式引用落空、空白)回 null。]
	""")]
	public ModelCap? Find(str Model){
		// 1: 解析輸入每次重取: 配置改了(加供應商、改能力)下一次 Find 即生效。
		var Ctx = ModelCatalog.Load(Cfg);
		var Hit = ModelCatalog.Resolve(Ctx, Model);
		if(Hit is null){
			return null;
		}
		// 2: 映射成中立形狀。窗口用回退後的終值(Resolve 已走完三級),
		//    能力三項用條目聲明(透傳合成的條目就是默認值: 工具真、圖片思考假)。
		return new ModelCap{
			Id = Hit.Id,
			ContextWindow = Hit.ContextWindow,
			SupportsTools = Hit.Entry.SupportsTools,
			SupportsImages = Hit.Entry.SupportsImages,
			SupportsThinking = Hit.Entry.SupportsThinking,
		};
	}
}
