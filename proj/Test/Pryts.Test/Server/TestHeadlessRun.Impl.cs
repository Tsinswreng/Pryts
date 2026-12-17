using Pryts.Headless;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 實現文件: --run 入口。
public partial class TestHeadlessRunner{

	static HeadlessArgs MkRunArgs(str Prompt){
		// TryParse 由參數列表構造; 這裏直接餵 --run 形狀, 保證與真實入口同一解析路徑。
		HeadlessArgs.TryParse(["--run", Prompt], out var Args, out _);
		return Args!;
	}

	public partial void RegisterRun(){
		this.AddTestCase(nameof(Run_EndTurn_ExitsZero), Run_EndTurn_ExitsZero!);
		this.AddTestCase(nameof(Run_NonEndTurn_ExitsOne), Run_NonEndTurn_ExitsOne!);
		this.AddTestCase(nameof(Run_WaitsForTitleWork_BeforeExit), Run_WaitsForTitleWork_BeforeExit!);
		this.AddTestCase(nameof(Run_NoTitleWork_DoesNotBlock), Run_NoTitleWork_DoesNotBlock!);
	}

	// 自然結束(end_turn)回 0。
	public partial async Task<nil> Run_EndTurn_ExitsZero(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		var R = new HeadlessRunner(Env.Store, Env.Agent, Env.Output);
		var Code = await R.RunAsync(MkRunArgs("嗨"), default);
		T(Code == 0, $"end_turn 應回 0, 實際 {Code}");
		return NIL;
	}

	// 非自然結束(max_steps/cancelled/error)回 1——腳本輪流驗證。
	public partial async Task<nil> Run_NonEndTurn_ExitsOne(obj? O){
		var T = Assert.IsTrue;
		foreach(var Stop in new[]{"max_steps", "cancelled", "error"}){
			using var Env = MkEnv();
			Env.Agent.StopScript.Enqueue(Stop);
			var R = new HeadlessRunner(Env.Store, Env.Agent, Env.Output);
			var Code = await R.RunAsync(MkRunArgs("嗨"), default);
			T(Code == 1, $"{Stop} 應回 1, 實際 {Code}");
		}
		return NIL;
	}

	// 等標題: 把手未完成前 RunAsync 不應返回; 完成後才返回 0。
	public partial async Task<nil> Run_WaitsForTitleWork_BeforeExit(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		var Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Env.Agent.TitleWork = Gate.Task;
		var R = new HeadlessRunner(Env.Store, Env.Agent, Env.Output);
		var Running = R.RunAsync(MkRunArgs("嗨"), default);
		// 給異步路徑時間走到「等標題」那一步。
		await Task.Delay(100);
		T(!Running.IsCompleted, "標題未完成前 RunAsync 不應返回");
		Gate.SetResult();
		var Code = await Running;
		T(Code == 0, "標題完成後應正常返回 0");
		return NIL;
	}

	// 把手爲 null(實現不產生標題)不阻塞, 直接收尾。
	public partial async Task<nil> Run_NoTitleWork_DoesNotBlock(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		// TitleWork 保持 null。
		var R = new HeadlessRunner(Env.Store, Env.Agent, Env.Output);
		var Code = await R.RunAsync(MkRunArgs("嗨"), default);
		T(Code == 0, "無標題工作應直接返回 0");
		return NIL;
	}
}
