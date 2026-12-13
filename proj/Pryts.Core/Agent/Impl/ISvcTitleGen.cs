namespace Pryts.Core.Agent;

using Tsinswreng.CsCore;

[Doc("""
會話標題的生成器。

*為何有這層*: 標題生成要讀日誌、調模型、寫回中繼資料，全都可以失敗；
把它從循環裡拆出來之後，循環只要「叫一次、失敗就忽略」，
測試也能單獨替換成固定值，不必讓標題請求干擾主流程的腳本。
""")]
public interface ISvcTitleGen {
	[Doc($$"""
	為會話生成標題並寫回中繼資料。
	*幂等*: 已經有標題時直接回 null，不重複生成。
	#Prm[{{nameof(SessId)}}][會話 id。]
	#Rtn[寫入的標題；不需要生成或生成失敗時為 null。]
	""")]
	Task<str?> GenTitle(str SessId, CT Ct);
}
