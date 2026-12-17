using Pryts.Core.Session;
using Pryts.Headless;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Server;

// 實現文件: --list 與 --delete 入口。
public partial class TestHeadlessRunner{

	public partial void RegisterListDelete(){
		this.AddTestCase(nameof(List_EmptyRoot_OkAndNoRows), List_EmptyRoot_OkAndNoRows!);
		this.AddTestCase(nameof(List_WithSessions_OkAndRows), List_WithSessions_OkAndRows!);
		this.AddTestCase(nameof(Delete_MissingSession_BadArgs), Delete_MissingSession_BadArgs!);
		this.AddTestCase(nameof(Delete_ExistingSession_OkAndGone), Delete_ExistingSession_OkAndGone!);
	}

	// 空儲存區: 列表成功(0)、無行。
	public partial async Task<nil> List_EmptyRoot_OkAndNoRows(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		HeadlessArgs.TryParse(["--list"], out var Args, out _);
		var R = new HeadlessRunner(Env.Store, null, Env.Output);
		var Code = await R.ListAsync(Args!, default);
		T(Code == 0, "空列表應回 0");
		T(Env.Output.Out.ToString()!.Length == 0, "空列表不應輸出任何行");
		return NIL;
	}

	// 有會話: 成功且逐行輸出。
	public partial async Task<nil> List_WithSessions_OkAndRows(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		await Env.Store.Create(new SessMeta{ Cwd = Env.BaseDir }, default);
		await Env.Store.Create(new SessMeta{ Cwd = Env.BaseDir }, default);
		HeadlessArgs.TryParse(["--list"], out var Args, out _);
		var R = new HeadlessRunner(Env.Store, null, Env.Output);
		var Code = await R.ListAsync(Args!, default);
		T(Code == 0, "列表應回 0");
		var Lines = Env.Output.Out.ToString()!.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		T(Lines.Length == 2, $"應輸出兩行, 實際 {Lines.Length}");
		return NIL;
	}

	// 刪不存在的會話: 參數錯(2), 不拋。
	public partial async Task<nil> Delete_MissingSession_BadArgs(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		HeadlessArgs.TryParse(["--delete", "01ARZ3NDEKTSV4RRFFQ69G5FAV"], out var Args, out _);
		var R = new HeadlessRunner(Env.Store, null, Env.Output);
		var Code = await R.DeleteAsync(Args!, default);
		T(Code == 2, "刪不存在的會話應回 2(參數錯)");
		return NIL;
	}

	// 刪存在的會話: 成功(0), 再列表已無此會話。
	public partial async Task<nil> Delete_ExistingSession_OkAndGone(obj? O){
		var T = Assert.IsTrue;
		using var Env = MkEnv();
		var Meta = await Env.Store.Create(new SessMeta{ Cwd = Env.BaseDir }, default);
		HeadlessArgs.TryParse(["--delete", Meta.Id], out var Args, out _);
		var R = new HeadlessRunner(Env.Store, null, Env.Output);
		var Code = await R.DeleteAsync(Args!, default);
		T(Code == 0, "刪除應回 0");
		T(await Env.Store.Get(Meta.Id, default) is null, "刪除後 Get 應回 null");
		return NIL;
	}
}
