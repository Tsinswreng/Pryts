namespace Pryts.Client.Net.Agent;

using Tsinswreng.CsCore;

[Doc("""
OpenAI 兼容協議接入的可調參數。

*為何獨立成選項類*: 重試與超時是實現策略而不是對外契約, 換供應商或調策略時不必改介面。
*為何不含位址與模型名*: 那三項是使用者配置, 一律按 `KeysAppCfg` 的三個鍵取,
不在這裡另開一份, 否則配置會有兩個出處。
""")]
public class OptLlmOpenAi{
	[Doc("""
	首次請求之外最多重試幾次。

	*只在還沒吐出任何片段時重試*: 吐過增量再重試, 介面上就會出現重複內容;
	已經收到部分的失敗一律以 Error 片段結束。
	""")]
	public i32 MaxRetries {get;set;} = 3;

	[Doc("""
	串流空閒超時: 超過這段時間沒有收到下一個事件就當超時。

	*為何是空閒而不是總時長*: 一次回覆可能持續數分鐘, 總時長上限會誤殺正常請求;
	真正該防的是「連線卡住、一個字都不來」。連線階段與逐事件讀取共用這一個上限。
	""")]
	public TimeSpan IdleTimeout {get;set;} = TimeSpan.FromSeconds(60);

	[Doc("指數退避的基礎等待時間: 第 n 次重試前等 Base * 2^(n-1)。")]
	public TimeSpan RetryBaseDelay {get;set;} = TimeSpan.FromMilliseconds(500);

	[Doc("指數退避的等待上限, 避免重試間隔無限增長。")]
	public TimeSpan RetryMaxDelay {get;set;} = TimeSpan.FromSeconds(8);
}
