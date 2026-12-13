namespace Pryts.Biz.Agent.Acp;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
ACP over stdio 的宿主: 把一條 stdin／stdout 變成一條 ACP 連線。

*它只做三件事*: 把日誌趕去 stderr、建一個 {{nameof(AcpServer)}}、跑到連線結束。
容器的裝配與命令列判斷留給呼叫方(服務端入口), 故本類沒有任何 DI 假設,
測試也能直接餵記憶體流。

*stdout 純淨是這裡的責任*: 建立時就把全域日誌的內層實現換成只寫 stderr 的那一個,
不論呼叫方先前有沒有設定過主控台日誌。協議訊息是 stdout 上唯一的東西,
否則客戶端會把日誌行當成 JSON-RPC 訊息, 整條連線當場廢掉。

*注意*: 宿主若在呼叫 {{nameof(Run)}} 之前已經設過 {{nameof(Pryts.Core.AppLog)}} 的內層日誌,
呼叫之後會被換掉; 要自訂日誌就在 `Run` 返回之後再設, 或直接自己建
{{nameof(AcpServer)}}(本類只是預設的宿主膠水)。
""")]
public static partial class AcpStdioHost {
	[Doc($$"""
	跑一次 ACP stdio 連線。

	*回傳即結束*: EOF(客戶端關閉輸入)或 {{nameof(Ct)}} 取消時返回;
	在飛的請求會先收尾, 但等待有上限。

	#Prm[In][輸入流, 通常是 stdin]
	#Prm[Out][輸出流, 通常是 stdout; 只放協議訊息]
	#Prm[Svc][引擎門面]
	#Prm[Store][會話持久化]
	#Prm[Ct][取消令牌]
	""")]
	public static partial Task Run(Stream In, Stream Out, IAgentSvc Svc, ISessionStore Store, CT Ct);

	[Doc($$"""
	跑一次 ACP stdio 連線, 並指定行為設定。

	*為何要這個重載*: 宿主知道配置裡的默認模型與可選模型清單;
	不傳進來, 客戶端看到的 model 下拉就是空的(協議合法但沒用)。
	既有的五參數版本等於傳 null, 行為與之前一致。

	#Prm[In][輸入流, 通常是 stdin]
	#Prm[Out][輸出流, 通常是 stdout; 只放協議訊息]
	#Prm[Svc][引擎門面]
	#Prm[Store][會話持久化]
	#Prm[Cfg][行為設定; null 表示用預設值]
	#Prm[Ct][取消令牌]
	""")]
	public static partial Task Run(
		Stream In, Stream Out, IAgentSvc Svc, ISessionStore Store, AcpServerCfg? Cfg, CT Ct
	);
}
