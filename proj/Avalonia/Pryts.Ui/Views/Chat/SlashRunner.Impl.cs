namespace Pryts.Ui.Views.Chat;

using Pryts.Client.Infra.Cfg;
using Pryts.Core.Agent;
using System.IO;
using Tsinswreng.CsCore;

// 實現文件：只放 SlashRunner 的函數實現，聲明見 SlashRunner.cs。
public partial class SlashRunner {
	public partial async Task<SlashRtn> Run(SlashCmd Cmd, CT Ct) {
		switch (Cmd.Kind) {
			case ESlashCmdKind.Clear:
				return await RunClear(Ct);
			case ESlashCmdKind.Compact:
				return await RunCompact(Ct);
			case ESlashCmdKind.Model:
				return await RunModel(Cmd.Arg, Ct);
			case ESlashCmdKind.Perm:
				return await RunPerm(Cmd.Arg, Ct);
			case ESlashCmdKind.Cwd:
				return await RunCwd(Cmd.Arg, Ct);
			default:
				// 未知命令不猜、不送模型；把可用命令整段回給使用者。
				return SlashRtn.Ok(Todo.I18n($"未知命令：{Cmd.Raw.Trim()}")
					+ "\n" + SlashCmd.Usage());
		}
	}

	[Doc("`/clear`：開一個同工作目錄、同模型的新會話。清空＝開新會話，不是刪日誌。")]
	async Task<SlashRtn> RunClear(CT Ct) {
		if (Agent is null || Store is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：會話服務尚未註冊，無法清空。"));
		}
		var Meta = await Store.Get(SessId, Ct);
		if (Meta is null) {
			return SlashRtn.Err(Todo.I18n("找不到當前會話，無法清空。"));
		}
		var NewMeta = await Agent.CreateSess(Meta.Cwd, Meta.Model, Ct);
		return SlashRtn.Ok(
			Todo.I18n($"已清空：開了一個新會話（{NewMeta.Id}），舊會話仍保留在清單裡。")
			,NewMeta.Id
		);
	}

	[Doc("`/compact`：無視閾值立即壓縮；歷史太短沒得壓時如實說。")]
	async Task<SlashRtn> RunCompact(CT Ct) {
		if (Compactor is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：壓縮器尚未註冊。"));
		}
		if (str.IsNullOrWhiteSpace(SessId)) {
			return SlashRtn.Err(Todo.I18n("尚未選擇會話。"));
		}
		try {
			var Done = await Compactor.ForceCompact(SessId, Ct);
			return Done
				? SlashRtn.Ok(Todo.I18n("已壓縮上下文。"))
				: SlashRtn.Ok(Todo.I18n("歷史太短，無需壓縮。"));
		} catch (Exception Ex) {
			return SlashRtn.Err(Todo.I18n("壓縮失敗：") + Ex.Message);
		}
	}

	[Doc("`/model [名稱]`：沒有參數時顯示當前模型，有參數時寫回會話中繼資料。")]
	async Task<SlashRtn> RunModel(str Arg, CT Ct) {
		if (Store is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：會話存儲尚未註冊。"));
		}
		var Meta = await Store.Get(SessId, Ct);
		if (Meta is null) {
			return SlashRtn.Err(Todo.I18n("找不到當前會話。"));
		}

		if (str.IsNullOrWhiteSpace(Arg)) {
			var Cur = str.IsNullOrWhiteSpace(Meta.Model)
				? Todo.I18n("（用全局預設）")
				: Meta.Model;
			return SlashRtn.Ok(Todo.I18n($"目前模型：{Cur}"));
		}

		Meta.Model = Arg.Trim();
		await Store.UpdateMeta(Meta, Ct);
		return SlashRtn.Ok(Todo.I18n($"已切換模型：{Meta.Model}（下一輪生效）"));
	}

	[Doc("`/perm [full|readonly]`：沒有參數時顯示，有參數時寫入配置並保存。")]
	async Task<SlashRtn> RunPerm(str Arg, CT Ct) {
		// 讀取走可替換委託（測試注入），默認讀全局配置。
		var CurRaw = ReadPermCfg?.Invoke() ?? AppCfg.Inst.Get(KeysAppCfg.PermMode);

		// 沒有參數＝查詢。
		if (str.IsNullOrWhiteSpace(Arg)) {
			var Cur = CurRaw == "readonly"
				? Todo.I18n("只讀")
				: Todo.I18n("完全");
			return SlashRtn.Ok(Todo.I18n($"目前權限：{Cur}"));
		}

		var Norm = Arg.Trim().ToLowerInvariant();
		if (Norm is not ("full" or "readonly")) {
			// 用法提示是資訊不是錯誤：使用者只是打錯參數，語氣與呈現都該是提示氣泡。
			return SlashRtn.Ok(Todo.I18n("用法：/perm full 或 /perm readonly"));
		}

		// 寫入走可替換委託；默認寫全局配置並異步保存。
		if (WritePermCfg is not null) {
			WritePermCfg(Norm);
			return SlashRtn.Ok(Todo.I18n($"權限已切換：{PermText(Norm)}"));
		}
		if (AppCfg.Inst.Writable is null) {
			return SlashRtn.Err(Todo.I18n("配置沒有可寫源：未能切換權限。"));
		}
		AppCfg.Inst.SetNoSave(KeysAppCfg.PermMode, Norm);
		try {
			await AppCfg.Inst.Save(Ct);
		} catch (Exception Ex) {
			return SlashRtn.Err(Todo.I18n("保存權限設定失敗：") + Ex.Message);
		}
		return SlashRtn.Ok(Todo.I18n($"權限已切換：{PermText(Norm)}（已保存）"));
	}

	[Doc("權限值的顯示文字。")]
	static str PermText(str Value) {
		return Value == "readonly"
			? Todo.I18n("只讀")
			: Todo.I18n("完全");
	}

	[Doc($$"""
	/cwd 命令：沒有參數時顯示目前工作目錄；
	有參數時走引擎 {{nameof(IAgentSvc.SetCwd)}}（中繼資料立即更新＋CfgChange 事件入日誌），
	之後同步掛工作目錄配置層（需-3：工作目錄的 .pryts.jsonc 覆蓋層跟着搬家）。
	路徑支援相對路徑（相對於進程當前目錄）與波浪號開頭（展開使用者目錄）。
	""")]
	async Task<SlashRtn> RunCwd(str Arg, CT Ct) {
		if (Agent is null || Store is null) {
			return SlashRtn.Err(Todo.I18n("未就緒：會話服務尚未註冊。"));
		}
		if (str.IsNullOrWhiteSpace(SessId)) {
			return SlashRtn.Err(Todo.I18n("尚未選擇會話。"));
		}
		var Meta = await Store.Get(SessId, Ct);
		if (Meta is null) {
			return SlashRtn.Err(Todo.I18n("找不到當前會話。"));
		}

		// 1: 沒有參數＝查詢。
		if (str.IsNullOrWhiteSpace(Arg)) {
			return SlashRtn.Ok(Todo.I18n($"目前工作目錄：{Meta.Cwd}"));
		}

		// 2: 規整路徑：展開 ~、相對路徑轉絕對。工作目錄必須是絕對路徑，
		//    否則工具的圍欄與側欄分組鍵都會不穩定。
		var Raw = Arg.Trim();
		str Full;
		try {
			if (Raw == "~" || Raw.StartsWith("~/") || Raw.StartsWith("~\\")) {
				var Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				Full = Path.GetFullPath(Path.Combine(Home, Raw[1..].TrimStart('/', '\\')));
			} else {
				Full = Path.GetFullPath(Raw);
			}
		} catch (Exception) {
			return SlashRtn.Err(Todo.I18n($"路徑無效：{Raw}"));
		}

		// 3: 引擎切換（寫 CfgChange 事件並廣播）；不存在時引擎會拋，轉成提示。
		try {
			await Agent.SetCwd(SessId, Full, Ct);
		} catch (Exception Ex) {
			return SlashRtn.Err(Todo.I18n("切換工作目錄失敗：") + Ex.Message);
		}

		// 4: 配置覆蓋層跟着搬家：之後本會話的讀配置都先看新目錄下的 .pryts.jsonc。
		AppCfg.Inst.SetWorkspaceDir(Full);
		return SlashRtn.Ok(Todo.I18n($"已切換工作目錄：{Full}"));
	}
}
