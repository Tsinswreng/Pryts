//Impl: 聲明見 TestLocalClientBoot.cs。
namespace Pryts.Test.Agent.Mcp;

using Pryts.Biz.LocalClient;
using Tsinswreng.CsTreeTest;

public partial class TestMcpTools{
	public partial void RegisterLocalClientBoot(){
		this.AddTestCase(nameof(Boot_LoadsAndStops), Boot_LoadsAndStops!);
		this.AddTestCase(nameof(Boot_LoadFailure_Swallowed), Boot_LoadFailure_Swallowed!);
		this.AddTestCase(nameof(Boot_StopFailure_Swallowed), Boot_StopFailure_Swallowed!);
		this.AddTestCase(nameof(Boot_Cancel_Rethrows), Boot_Cancel_Rethrows!);
	}

	public partial async Task<nil> Boot_LoadsAndStops(obj? O){
		var T = Assert.IsTrue;
		var Host = new FakeMcpHost();

		await LocalClientBoot.Start(Host, default);
		await LocalClientBoot.Stop(Host, default);

		T(Host.LoadCalls == 1, $"應載入一次，實際 {Host.LoadCalls} 次");
		T(Host.DisposeCalls == 1, $"應關閉一次，實際 {Host.DisposeCalls} 次");
		return NIL;
	}

	public partial async Task<nil> Boot_LoadFailure_Swallowed(obj? O){
		var T = Assert.IsTrue;
		var Host = new FakeMcpHost{ LoadThrows = new InvalidOperationException("boom") };

		var Thrown = false;
		try{
			await LocalClientBoot.Start(Host, default);
		} catch(Exception){
			Thrown = true;
		}

		T(!Thrown, "載入失敗不該往上拋");
		T(Host.LoadCalls == 1, "仍應嘗試過載入");
		return NIL;
	}

	public partial async Task<nil> Boot_StopFailure_Swallowed(obj? O){
		var T = Assert.IsTrue;
		var Host = new FakeMcpHost{ DisposeThrows = new InvalidOperationException("boom") };

		var Thrown = false;
		try{
			await LocalClientBoot.Stop(Host, default);
		} catch(Exception){
			Thrown = true;
		}

		T(!Thrown, "關閉失敗不該往上拋");
		T(Host.DisposeCalls == 1, "仍應嘗試過關閉");
		return NIL;
	}

	public partial async Task<nil> Boot_Cancel_Rethrows(obj? O){
		var T = Assert.IsTrue;
		using var Cts = new CancellationTokenSource();
		Cts.Cancel();
		var Host = new FakeMcpHost{ LoadThrows = new OperationCanceledException() };

		var Canceled = false;
		try{
			await LocalClientBoot.Start(Host, Cts.Token);
		} catch(OperationCanceledException){
			Canceled = true;
		}

		T(Canceled, "取消應原樣往上拋");
		return NIL;
	}
}
