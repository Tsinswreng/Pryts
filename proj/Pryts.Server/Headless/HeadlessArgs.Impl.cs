namespace Pryts.Server.Headless;

using Tsinswreng.CsCore;

// 實現文件：只放 HeadlessArgs 的實現，聲明見 HeadlessArgs.cs。

public partial class HeadlessArgs {

	public static partial bool TryParse(IList<str> Args, out HeadlessArgs Parsed, out str? Error) {
		var R = new HeadlessArgs();
		Parsed = R;
		Error = null;
		var WantRun = false;
		var WantList = false;
		var WantDelete = false;

		for (var i = 0; i < Args.Count; i++) {
			var Raw = Args[i];
			if (str.IsNullOrWhiteSpace(Raw)) {
				continue;
			}

			// 1: 只接受 `--name value` 與 `--name=value`。
			if (!Raw.StartsWith("--", StringComparison.Ordinal)) {
				Error = $"無法辨識的參數：{Raw}";
				return false;
			}
			var Name = Raw;
			str? Inline = null;
			var Eq = Raw.IndexOf('=');
			if (Eq > 2) {
				Name = Raw[..Eq];
				Inline = Raw[(Eq + 1)..];
			}
			Name = Name.ToLowerInvariant();

			switch (Name) {
				case "--run": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.Prompt = Value;
					WantRun = true;
					break;
				}

				case "--list":
					if (Inline is not null) {
						Error = "--list 不接受值。";
						return false;
					}
					WantList = true;
					break;

				case "--delete": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.DeleteId = Value;
					WantDelete = true;
					break;
				}

				case "--sys-prompt": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.SysPrompt = Value;
					break;
				}

				case "--cfg": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.CfgPath = Value;
					break;
				}

				case "--json":
					if (Inline is not null) {
						Error = "--json 不接受值。";
						return false;
					}
					R.Json = true;
					break;

				case "--verbose":
					if (Inline is not null) {
						Error = "--verbose 不接受值。";
						return false;
					}
					R.Verbose = true;
					break;

				case "--cwd": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.Cwd = Value;
					break;
				}

				case "--model": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.Model = Value;
					break;
				}

				case "--session": {
					if (!TakeValue(Args, ref i, Inline, Name, out var Value, out var TakeErr)) {
						Error = TakeErr;
						return false;
					}
					R.SessionId = Value;
					break;
				}

				default:
					Error = $"未知的選項：{Raw}";
					return false;
			}
		}

		// 2: 模式必須恰好選一個。多個都給代表呼叫方不確定要做什麼，直接拒絕比猜好。
		var ModeCount = (WantRun ? 1 : 0) + (WantList ? 1 : 0) + (WantDelete ? 1 : 0);
		if (ModeCount != 1) {
			Error = ModeCount == 0
				? "需要 --run \"<提示詞>\"、--list 或 --delete <會話id>。"
				: "--run／--list／--delete 只能選一個。";
			return false;
		}

		if (WantList) {
			R.Mode = EHeadlessMode.List;
			// 列表模式沒有「工作目錄／模型／續用會話／系統提示」的語義；
			// 給了就是理解錯了，明確報錯而不是默默忽略。
			if (R.Cwd is not null || R.Model is not null || R.SessionId is not null
				|| R.SysPrompt is not null) {
				Error = "--list 不接受 --cwd／--model／--session／--sys-prompt。";
				return false;
			}
			return true;
		}

		if (WantDelete) {
			R.Mode = EHeadlessMode.Delete;
			// 刪除只需要會話 id；其他設定對它沒有意義。
			if (R.Cwd is not null || R.Model is not null || R.SessionId is not null
				|| R.SysPrompt is not null) {
				Error = "--delete 不接受 --cwd／--model／--session／--sys-prompt。";
				return false;
			}
			if (str.IsNullOrWhiteSpace(R.DeleteId)) {
				Error = "--delete 需要會話 id。";
				return false;
			}
			return true;
		}

		R.Mode = EHeadlessMode.Run;
		if (str.IsNullOrWhiteSpace(R.Prompt)) {
			Error = "--run 需要非空的提示詞。";
			return false;
		}
		return true;
	}

	public static partial str Usage() {
		return """
用法：
  Pryts.Server --run "<提示詞>" [--cwd <路徑>] [--model <名>] [--session <id>]
                [--sys-prompt <文字>] [--json] [--verbose] [--cfg <路徑>]
  Pryts.Server --list [--json] [--cfg <路徑>]
  Pryts.Server --delete <會話id> [--cfg <路徑>]

說明：
  --run         跑一輪；助手正文寫標準輸出，工具摘要寫標準錯誤。
  --session     續用既有會話；不能再配 --cwd（工作目錄綁在會話上）。
  --sys-prompt  設定本次會話的系統提示覆寫（只取代「基礎指令」那一段）。
  --json        事件以 JSONL 逐條寫標準輸出（含正文那條）。
  --verbose     連引擎日誌與堆棧一起寫標準錯誤；默認只給一行可讀的錯誤。
  --list        列出會話：id、標題、更新時間。
  --delete      刪除一個會話（不可逆）；不存在時退出碼 2。
  --cfg         使用指定的配置檔（通常在裡面放 API 金鑰）。

退出碼：0 成功、1 模型或工具失敗、2 參數錯。
""";
	}

	[Doc("""
	取一個選項的值：先看 `--name=value` 的行內值，再看下一個參數。
	*為何下一個參數以 `--` 開頭就當缺值*: 提示詞以 `--` 開頭的情況少見，
	而「把下一個選項當成值吃掉」會讓錯誤更難懂；寧可明確報缺值。
	""")]
	static bool TakeValue(
		IList<str> Args,
		ref i32 Index,
		str? Inline,
		str Name,
		out str Value,
		out str? Error
	) {
		Value = "";
		Error = null;
		if (Inline is not null) {
			Value = Inline;
			return true;
		}
		if (Index + 1 < Args.Count) {
			var Next = Args[Index + 1];
			if (!Next.StartsWith("--", StringComparison.Ordinal)) {
				Index++;
				Value = Next;
				return true;
			}
		}
		Error = $"選項 {Name} 缺少值。";
		return false;
	}
}
