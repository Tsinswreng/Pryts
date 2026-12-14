namespace Pryts.Biz.Agent.Web;

using Microsoft.Extensions.DependencyInjection;
using Tsinswreng.CsCore;

[Doc("""
Web 工具集的依賴注入裝配。

*為何抓取器是單例*: 兩個工具與搜尋器共用同一個 `HttpClient` 與同一份選項;
每次 new 一個會各自持有連線池, 也讓「超時改一處」失效。

*呼叫時機*: 必須在解析 `IToolRegistry` 之前呼叫, 工具才會被收進註冊表。
""")]
public static partial class DiWeb{
	[Doc("""
	註冊 Web 抓取器、搜尋器與兩個工具。
	#Rtn[同一個 `IServiceCollection`, 便於串接。]
	#Prm[AllowPrivate][是否允許抓私網位址; 由宿主從配置讀出後傳入。]
	""")]
	public static partial IServiceCollection SetupWeb(this IServiceCollection z, bool AllowPrivate = false);
}
