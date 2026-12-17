namespace Pryts.Headless;

using Pryts.Core.Agent;
using Pryts.Core.Infra.Json;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

// 實現文件：只放 HeadlessRunner 的實現，聲明見 HeadlessRunner.cs。

public partial class HeadlessRunner {
	public partial HeadlessRunner(ISessionStore Store, IAgentSvc? Agent, HeadlessOutput Output) {
		this.Store = Store;
		this.Agent = Agent;
		this.Output = Output;
	}

	public partial async Task<i32> RunAsync(HeadlessArgs Args, CT Ct) {
		// 0: 跑一輪必須有會話服務；列表模式不建 Runner 的這一條路。
		var Agent = this.Agent;
		if (Agent is null) {
			Output.EmitHuman("[錯誤] 會話服務未就緒。");
			return HeadlessExit.Failure;
		}

		// 1: 決定要在哪個會話上跑。
		SessMeta Meta;
		if (!str.IsNullOrWhiteSpace(Args.SessionId)) {
			// 1.1: 續用既有會話。工作目錄綁在會話上，這裡改不了，故明確拒絕而不是默默忽略。
			if (!str.IsNullOrWhiteSpace(Args.Cwd)) {
				Output.EmitHuman("[錯誤] 續用會話時不能改工作目錄（--cwd）。");
				return HeadlessExit.BadArgs;
			}
			var Found = await Store.Get(Args.SessionId!, Ct);
			if (Found is null) {
				Output.EmitHuman($"[錯誤] 找不到會話：{Args.SessionId}");
				return HeadlessExit.BadArgs;
			}
			Meta = Found;
		}
		else {
			// 1.2: 新建會話。模型可只在本輪覆蓋，故這裡也傳給 CreateSess 作為會話默認。
			Meta = await Agent.CreateSess(Args.Cwd, Args.Model, Ct);
		}

		// 2: 會話 id 走 stderr：stdout 只留正文，才可以直接接管。
		Output.EmitHuman($"[會話] {Meta.Id}");

		// 2.5: 系統提示覆寫。寫進 meta 之後，提示詞組裝每次都會讀到它。
		if (!str.IsNullOrWhiteSpace(Args.SysPrompt)) {
			Meta.SystemPrompt = Args.SysPrompt;
			await Store.UpdateMeta(Meta, Ct);
		}

		// 3: 跑一輪。任何例外都當成失敗，不用堆棧污染輸出。
		str Stop;
		try {
			Stop = await Agent.Prompt(
				new PromptReq {
					SessId = Meta.Id,
					Text = Args.Prompt,
					Model = Args.Model,
				},
				new HeadlessSink(Output),
				Ct
			);
		}
		catch (OperationCanceledException) {
			Output.EmitHuman("[失敗] 已取消。");
			return HeadlessExit.Failure;
		}
		catch (Exception Ex) {
			Output.EmitErr(Ex.Message);
			return HeadlessExit.Failure;
		}

		// 4: 等標題生成。它平常是背景工作，但這是一次性進程：
		//    不等它，剛生成的標題會隨進程一起消失。
		//    經契約把手(IAgentSvc.LastTitleWork)等, 不窺探具體實現——
		//    換掉引擎實現的宿主同樣能等到; null 表示該實現不產生標題工作, 跳過即可。
		if (Agent.LastTitleWork is { } TitleTask) {
			try {
				await TitleTask;
			}
			catch (Exception Ex) {
				// 標題生成器自己已把錯誤吞掉；這裡只兜底，不影響退出碼。
				Output.EmitHuman("[警告] 標題生成失敗：" + Ex.Message);
			}
		}

		// 5: 只有自然結束才算成功；max_steps／error／cancelled 都是失敗。
		if (Stop == SvcStopReason.EndTurn) {
			return HeadlessExit.Ok;
		}
		Output.EmitHuman($"[失敗] 本輪未自然結束：{Stop}");
		return HeadlessExit.Failure;
	}

	public partial async Task<i32> DeleteAsync(HeadlessArgs Args, CT Ct) {
		var Id = Args.DeleteId ?? "";
		// 1: 先確認存在，才能把「不存在」明確回成參數錯（退出碼 2）。
		//    id 本身不合法（含分隔符、不是 ULID）也是參數錯，不能當成執行失敗。
		SessMeta? Meta;
		try {
			Meta = await Store.Get(Id, Ct);
		}
		catch (ArgumentException Ex) {
			Output.EmitErr(Ex.Message);
			return HeadlessExit.BadArgs;
		}
		if (Meta is null) {
			Output.EmitErr($"找不到會話：{Id}");
			return HeadlessExit.BadArgs;
		}

		// 2: 刪除整個目錄。失敗（佔用、權限）是執行失敗，不是參數錯。
		try {
			await Store.Delete(Id, Ct);
		}
		catch (ArgumentException Ex) {
			Output.EmitErr(Ex.Message);
			return HeadlessExit.BadArgs;
		}
		catch (Exception Ex) {
			Output.EmitErr("刪除失敗：" + Ex.Message);
			return HeadlessExit.Failure;
		}

		// 3: 成功時在標準輸出留一行，方便腳本確認。
		Output.Out.WriteLine($"已刪除會話 {Id}");
		Output.Out.Flush();
		return HeadlessExit.Ok;
	}

	public partial async Task<i32> ListAsync(HeadlessArgs Args, CT Ct) {
		var List = await Store.List(Ct);
		foreach (var Meta in List) {
			// JSON 模式逐條輸出中繼資料；否則給人讀的三欄。
			var Line = Args.Json
				? AppJson.Inst.Serialize(Meta, AppJsonCtx.Default.SessMeta)
				: HeadlessOutput.MkListLine(Meta);
			Output.Out.WriteLine(Line);
		}
		Output.Out.Flush();
		return HeadlessExit.Ok;
	}
}
