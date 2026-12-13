namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Tsinswreng.CsCore;

[Doc("""
{{nameof(AcpUnsupportedMethods)}} 的實現。

*表建一次就好*: 內容是常量, 每次查詢重建只是浪費; 用 {{nameof(Lazy<>)}} 保証只建一次,
且建好之後只讀, 不需要鎖。
""")]
public static partial class AcpUnsupportedMethods {
	[Doc("""
	建表。

	#Rtn[方法名 → 原因]
	""")]
	static Dictionary<str, str> MkTable() {
		// 1: 每一條都寫清楚「本端為什麼不做」, 而不是只說 not supported。
		var Items = new List<AcpUnsupportedMethod> {
			Mk("fs/read_text_file", "Client filesystem access is not supported; Pryts reads files through its own tools."),
			Mk("fs/write_text_file", "Client filesystem access is not supported; Pryts writes files through its own tools."),
			Mk("terminal/create", "Client terminals are not supported; Pryts runs commands through its own tools."),
			Mk("terminal/output", "Client terminals are not supported."),
			Mk("terminal/release", "Client terminals are not supported."),
			Mk("terminal/wait_for_exit", "Client terminals are not supported."),
			Mk("terminal/kill", "Client terminals are not supported."),
			Mk("session/set_mode", "Session modes are not supported; Pryts has exactly two permission modes and no per-call approval."),
			Mk("session/load", "Replaying an existing transcript is not supported; use session/resume and replay stored updates yourself."),
			Mk("session/delete", "Deleting sessions is not supported."),
			Mk("session/set_title", "Session titles are maintained by Pryts itself."),
			Mk("session/request_permission", "Pryts never asks per call: tool permission is decided locally by permission mode."),
			Mk("session/fork", "Forking sessions is not supported."),
			Mk("session/available_commands", "Slash commands are not part of this agent's surface."),
		};
		// 2: 折成字典; 重複的方法名會在這裡直接拋, 不會靜默覆蓋。
		var R = new Dictionary<str, str>(StringComparer.Ordinal);
		foreach (var Item in Items) {
			R.Add(Item.Method, Item.Reason);
		}
		return R;
	}

	[Doc("""
	建一條條目。

	#Prm[Method][方法名]
	#Prm[Reason][原因]
	#Rtn[條目]
	""")]
	static AcpUnsupportedMethod Mk(str Method, str Reason) {
		return new AcpUnsupportedMethod { Method = Method, Reason = Reason };
	}

	public static partial IList<AcpUnsupportedMethod> All() {
		// 1: 由字典投影成條目清單; 順序即建表順序, 客戶端只讀。
		var R = new List<AcpUnsupportedMethod>(Table.Value.Count);
		foreach (var Pair in Table.Value) {
			R.Add(Mk(Pair.Key, Pair.Value));
		}
		return R;
	}

	public static partial str? FindReason(str Method) {
		// 1: 查不到就是「本端連這個方法名都不認識」, 由上層回通用訊息。
		return Table.Value.TryGetValue(Method, out var Reason) ? Reason : null;
	}
}
