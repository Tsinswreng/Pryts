namespace Pryts.Biz.Agent.Tools;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Core.Tools;

// 實現文件：只放 ListAgentsTool 的函數實現，聲明見 ListAgentsTool.cs。
public partial class ListAgentsTool {
	public partial ListAgentsTool(ISessionStore? Store) {
		this.Store = Store;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 本工具沒有參數；仍先驗 JSON，避免模型給出畸形內容時靜默忽略。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (Store is null) {
			return ToolOuts.Err("Session store is not available; cannot list subagents.");
		}

		// 2: 取全部會話再按 ParentId 過濾。存儲沒有按父查詢的介面，
		//    會話量以百計，一次列出的成本可接受。
		IList<SessMeta> All;
		try {
			All = await Store.List(Ct);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to list sessions: {ex.Message}");
		}

		var Children = All
			.Where(One => string.Equals(One.ParentId, Ctx.SessId, StringComparison.Ordinal))
			.ToList();
		if (Children.Count == 0) {
			return ToolOuts.Ok("No subagents in this session.");
		}

		// 3: 逐個推狀態。讀日誌失敗只讓該項顯示 unknown，不讓整個清單失敗。
		var Sb = new StringBuilder();
		Sb.Append($"Subagents ({Children.Count}):\n");
		foreach (var Child in Children) {
			var Status = await DeriveStatus(Store, Child.Id, Ct);
			var Title = str.IsNullOrWhiteSpace(Child.Title) ? "(untitled)" : Child.Title;
			var Updated = DateTimeOffset.FromUnixTimeMilliseconds(Child.UpdatedAt)
				.ToString("yyyy-MM-ddTHH:mm:sszzz");
			Sb.Append(Child.Id).Append('\t')
				.Append(ToolOuts.TruncateLine(Title, 80)).Append('\t')
				.Append(Status).Append('\t')
				.Append(Child.Cwd).Append('\t')
				.Append(Updated).Append('\n');
		}
		return ToolOuts.Ok(Sb.ToString());
	}

	[Doc("按事件日誌推導子會話狀態；讀不到時回 unknown。")]
	internal static async Task<str> DeriveStatus(ISessionStore Store, str SessId, CT Ct) {
		var Status = "idle";
		try {
			await foreach (var Ev in Store.Read(SessId, Ct)) {
				switch (Ev.Type) {
					case ESessEvType.TurnStart:
						Status = "running";
						break;
					case ESessEvType.TurnEnd:
						Status = "idle";
						break;
					case ESessEvType.Err:
						Status = "error";
						break;
					case ESessEvType.Subagent:
						if (!str.IsNullOrWhiteSpace(Ev.SubagentState)) {
							Status = Ev.SubagentState;
						}
						break;
				}
			}
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return "unknown";
		}
		return Status;
	}
}
