namespace Pryts.Biz.Agent.Acp;

using Tsinswreng.CsCore;

[Doc("""
往客戶端寫協議訊息的出口。

*為何要有接口*: 事件投影與方法處理器只需要「送一條通知」, 不該知道底下是 stdout 還是記憶體流;
測試用記憶體流, 正式跑用 stdout, 介面不變。
""")]
public interface IAcpOut {
	[Doc("客戶端已斷線(寫入失敗)為真; 之後的寫入直接丟棄, 不再反覆失敗。")]
	bool IsBroken { get; }

	[Doc("""
	寫一行協議訊息。

	#Prm[Line][不含換行的 JSON 文字; 本方法負責補換行與沖出]
	#Prm[Ct][取消令牌]
	""")]
	Task SendLine(str Line, CT Ct);

	[Doc($$"""
	把出口標記為已關閉; 之後的寫入一律丟棄。

	*誰呼用它*: 連線收尾逾時後由 {{nameof(AcpServer)}} 呼用。
	標記之後仍在飛的任務即使醒來寫回應, 也不會去碰已關閉的流。
	""")]
	void Close();

	[Doc("""
	送一條通知。

	#Prm[Method][方法名]
	#Prm[ParamsJson][參數物件的 JSON 文字]
	#Prm[Ct][取消令牌]
	""")]
	Task SendNotification(str Method, str ParamsJson, CT Ct);
}

[Doc("""
{{nameof(IAcpOut)}} 的預設實現: 一條一條寫進流, 寫完立刻沖出。

*為何要序列化寫入*: 一輪提示裡事件回調與請求回應可能同時發生;
若兩個執行緒各自寫半條訊息, 客戶端會收到交錯的兩半, 整條連線就廢了。
故所有寫入都過同一把異步鎖。
*為何失敗要吞掉*: 客戶端斷線後引擎還在跑, 逐條往外拋只會把事件回調攪爛;
本類把失敗記成 {{nameof(IsBroken)}}, 由讀取迴圈的 EOF 去結束整個連線。
""")]
public partial class AcpOut : IAcpOut {
	[Doc("目標流; 通常是 stdout。")]
	public Stream Out { get; set; }

	[Doc("寫入序列化鎖; 一次只允許一條訊息。")]
	readonly SemaphoreSlim _Lock = new(1, 1);

	[Doc("換行位元組; 每條訊息結尾都要, 用來切分訊息。")]
	static readonly u8[] NewLine = [(u8)'\n'];

	[Doc("""
	建一個出口。

	#Prm[Out][目標流]
	""")]
	public partial AcpOut(Stream Out);

	[Doc("""
	#See[{{nameof(IAcpOut.IsBroken)}}]
	""")]
	public bool IsBroken { get; private set; }

	[Doc("""
	#See[{{nameof(IAcpOut.SendLine)}}]
	""")]
	public partial Task SendLine(str Line, CT Ct);

	[Doc("""
	#See[{{nameof(IAcpOut.SendNotification)}}]
	""")]
	public partial Task SendNotification(str Method, str ParamsJson, CT Ct);

	[Doc("""
	#See[{{nameof(IAcpOut.Close)}}]
	""")]
	public partial void Close();
}
