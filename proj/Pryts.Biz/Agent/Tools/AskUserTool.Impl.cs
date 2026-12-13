namespace Pryts.Biz.Agent.Tools;

using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

// 實現文件：只放 AskUserTool 的函數實現，聲明見 AskUserTool.cs。
public partial class AskUserTool {
	public partial AskUserTool(IUserAsk? UserAsk) {
		this.UserAsk = UserAsk;
	}

	public partial async Task<ToolOut> Run(ToolCall Call, IToolCtx Ctx, CT Ct) {
		// 1: 解析參數。options 支援字串與 {label, description} 兩種寫法。
		using var A = ToolArgs.TryParse(Call.ArgsJson, out var ArgErr);
		if (A is null) {
			return ToolOuts.Err(ArgErr!);
		}
		if (!A.TryGetStr("question", out var Question, out var E1)) {
			return ToolOuts.Err(E1!);
		}
		if (str.IsNullOrWhiteSpace(Question)) {
			return ToolOuts.Err("Argument `question` must not be empty.");
		}
		if (!A.TryGetOptArray("options", out var RawOptions, out var E2)) {
			return ToolOuts.Err(E2!);
		}

		var Req = new AskReq { Question = Question };
		if (RawOptions is not null) {
			var Index = 0;
			foreach (var Elem in RawOptions.Value.EnumerateArray()) {
				var Option = new AskOption();
				if (Elem.ValueKind == JsonValueKind.String) {
					Option.Label = Elem.GetString()!;
				} else if (Elem.ValueKind == JsonValueKind.Object) {
					if (!Elem.TryGetProperty("label", out var LabelElem)
						|| LabelElem.ValueKind != JsonValueKind.String) {
						return ToolOuts.Err(
							$"Argument `options[{Index}].label` must be a string."
						);
					}
					Option.Label = LabelElem.GetString()!;
					if (Elem.TryGetProperty("description", out var DescElem)
						&& DescElem.ValueKind is not JsonValueKind.Null) {
						if (DescElem.ValueKind != JsonValueKind.String) {
							return ToolOuts.Err(
								$"Argument `options[{Index}].description` must be a string."
							);
						}
						Option.Description = DescElem.GetString();
					}
				} else {
					return ToolOuts.Err(
						$"Argument `options[{Index}]` must be a string or an object, but got {Elem.ValueKind}."
					);
				}
				if (str.IsNullOrWhiteSpace(Option.Label)) {
					return ToolOuts.Err($"Argument `options[{Index}].label` must not be empty.");
				}
				Req.Options.Add(Option);
				Index++;
			}
		}

		// 2: 宿主沒有提問能力：回 Skipped，讓模型自行決定下一步。
		if (UserAsk is null) {
			return ToolOuts.Ok(
				"Skipped: the current host has no user-ask capability. "
				+ "Continue with a stated assumption instead of waiting."
			);
		}

		// 3: 問。任何實作都不該拋；若真拋了也轉成工具錯誤，不讓 UI 例外穿出去。
		AskAns Ans;
		try {
			Ans = await UserAsk.Ask(Req, Ct);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			return ToolOuts.Err($"Failed to ask the user: {ex.Message}");
		}

		if (Ans.Skipped) {
			return ToolOuts.Ok(
				"Skipped: no answer was provided (no user available, timeout, or the question was dismissed)."
			);
		}

		var Sb = new System.Text.StringBuilder();
		if (!str.IsNullOrWhiteSpace(Ans.Selected)) {
			Sb.Append("Selected: ").Append(Ans.Selected).Append('\n');
		}
		if (!str.IsNullOrWhiteSpace(Ans.Custom)) {
			Sb.Append("Answer: ").Append(Ans.Custom).Append('\n');
		}
		if (Sb.Length == 0) {
			Sb.Append("Skipped: the user returned an empty answer.");
		}
		return ToolOuts.Ok(Sb.ToString());
	}
}
