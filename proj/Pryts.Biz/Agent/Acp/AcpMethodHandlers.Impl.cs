namespace Pryts.Biz.Agent.Acp;

using System.Text.Json;
using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("{{nameof(AcpMethodHandlers)}} 的共用實現: 建表、路由、參數與結果的成形。")]
public partial class AcpMethodHandlers {
	public partial AcpMethodHandlers(
		IAgentSvc Svc
		, ISessionStore Store
		, AcpSessRegistry Sessions
		, AcpServerCfg Cfg
	) {
		// 1: 四個依賴都是必需的; 少一個就有方法無法誠實作答。
		this.Svc = Svc ?? throw new ArgumentNullException(nameof(Svc));
		this.Store = Store ?? throw new ArgumentNullException(nameof(Store));
		this.Sessions = Sessions ?? throw new ArgumentNullException(nameof(Sessions));
		this.Cfg = Cfg ?? throw new ArgumentNullException(nameof(Cfg));

		// 2: 先建空表, 再由 BuildTable 綁方法; 表本身建好後不再改, 故不需要鎖。
		Table = new Dictionary<str, FnAcpMethod>(StringComparer.Ordinal);
		BuildTable();
	}

	public partial FnAcpMethod? Find(str Method) {
		// 1: 查不到就是「本端沒有這個方法」, 由呼叫方回 -32601。
		return Table.TryGetValue(Method, out var Fn) ? Fn : null;
	}

	partial void BuildTable() {
		// 1: 一行一個方法; 名字全部來自 AcpMethods, 不在這裡出現字串字面量。
		Table[AcpMethods.Initialize] = HandleInitialize;
		Table[AcpMethods.Authenticate] = HandleAuthenticate;
		Table[AcpMethods.SessionNew] = HandleSessionNew;
		Table[AcpMethods.SessionPrompt] = HandleSessionPrompt;
		Table[AcpMethods.SessionList] = HandleSessionList;
		Table[AcpMethods.SessionResume] = HandleSessionResume;
		Table[AcpMethods.SessionClose] = HandleSessionClose;
		Table[AcpMethods.SessionDelete] = HandleSessionDelete;
		Table[AcpMethods.SessionSetConfigOption] = HandleSessionSetConfigOption;
	}

	private partial str MkConfigOptionsJson(AcpSession Sess) {
		return AcpJson.Write(W => {
			W.WriteStartArray();
			W.WriteStartObject();
			W.WriteString(AcpWire.Id, AcpWire.ConfigModelId);
			W.WriteString(AcpWire.Name, AcpTexts.ModelOptionName);
			// 1: 沒有當前值也沒有候選值 = 宿主沒配置模型。空下拉本身看不出原因,
			//    故用 description 明確說明「未配置」, 而不是讓客戶端以為壞了。
			var Choices = MkModelChoices(Sess);
			if (Choices.Count == 0) {
				W.WriteString(AcpWire.Description, AcpTexts.ModelNotConfigured);
			}
			W.WriteString(AcpWire.ContentType, AcpWire.ConfigType);
			// 2: 當前值一定寫(可能是空字串: 表示還沒選); 客戶端靠它顯示目前模型。
			W.WriteString(AcpWire.CurrentValue, Sess.Model ?? "");
			W.WriteStartArray(AcpWire.Options);
			// 3: 可選值 = 宿主給的清單 + 當前值(避免「當前值不在清單裡」這種不一致)。
			foreach (var Model in Choices) {
				W.WriteStartObject();
				W.WriteString(AcpWire.Value, Model);
				W.WriteString(AcpWire.Name, Model);
				W.WriteEndObject();
			}
			W.WriteEndArray();
			W.WriteEndObject();
			W.WriteEndArray();
		});
	}

	[Doc("""
	列出可選模型: 宿主的清單在前, 當前模型若不在清單裡則補在最後。

	*為何要補*: 會話可能是用一個不在當前清單裡的模型建的(例如改了配置);
	若客戶端在下拉裡看不到當前值, 會以為選項壞了。

	#Prm[Sess][會話]
	#Rtn[去重後的模型名清單]
	""")]
	private partial IList<str> MkModelChoices(AcpSession Sess) {
		var R = new List<str>();
		var Seen = new HashSet<str>(StringComparer.Ordinal);
		// 1: 宿主給的選項。
		foreach (var Model in Cfg.ModelOptions) {
			if (Model.Length > 0 && Seen.Add(Model)) {
				R.Add(Model);
			}
		}
		// 2: 當前模型。
		if (Sess.Model is { Length: > 0 } Current && Seen.Add(Current)) {
			R.Add(Current);
		}
		return R;
	}

	private partial AcpMethodRtn? ChkUnsupportedExtras(AcpParams P) {
		// 1: MCP 伺服器: 明確拒絕(不靜默忽略)。
		//    *架構決策(記錄在案)*: Pryts 的 MCP 是「應用級配置」——清單住在 KeysAppCfg.McpServers,
		//    工具統一經註冊表進模型, 並受權限模式與命令閘門管轄。
		//    若接受客戶端逐會話透傳 mcpServers, 等於在權限與閘門之外另開一條掛載通道:
		//    客戶端塞進來的工具既不走應用配置、也不受閘門審查, 模型的能力面就繞開了
		//    使用者的控制。要支援得先回答「透傳工具算不算只讀模式下的副作用」,
		//    在那之前一律回 BadParams, 錯誤訊息指向應用級配置。
		if (P.TryArr(AcpWire.McpServers, out var Mcp) && Mcp.GetArrayLength() > 0) {
			return AcpMethodRtn.BadParams(
				"MCP servers are not accepted per session; "
				+ "configure them in the application config (KeysAppCfg.McpServers) instead."
			);
		}
		// 2: 附加工作目錄: 本端只有一個工作目錄。
		if (P.TryArr(AcpWire.AdditionalDirectories, out var Dirs) && Dirs.GetArrayLength() > 0) {
			return AcpMethodRtn.BadParams(
				"Additional directories are not supported; a session has exactly one working directory."
			);
		}
		// 3: 系統提示詞: 本端的提示詞由引擎自己組, 客戶端不可覆蓋。
		if (P.Has(AcpWire.SystemPrompt)) {
			return AcpMethodRtn.BadParams(
				"A client-supplied system prompt is not supported."
			);
		}
		return null;
	}

	private static partial str NormPath(str Path) {
		// 1: 去掉結尾分隔符後再按 Windows 的習慣做不分大小寫比較用鍵;
		//    這裡只產生比較鍵, 不改變實際使用的路徑。
		var Trimmed = System.IO.Path.TrimEndingDirectorySeparator(Path);
		return Trimmed.Replace('\\', '/').ToLowerInvariant();
	}

	private static partial str MkStopReasonJson(str Reason) {
		return AcpJson.Write(W => {
			W.WriteStartObject();
			W.WriteString(AcpWire.StopReason, Reason);
			W.WriteEndObject();
		});
	}

	private static partial bool TryCwd(AcpParams P, out str Cwd) {
		// 1: 必須是字串, 且必須是絕對路徑; 相對路徑的「基準」在協議裡沒有定義。
		if (!P.TryStr(AcpWire.Cwd, out var Raw) || Raw.Length == 0
			|| !System.IO.Path.IsPathFullyQualified(Raw)) {
			Cwd = "";
			return false;
		}
		// 2: 用正規化後的路徑當會話工作目錄, 免得以後比較時被結尾分隔符坑到。
		Cwd = System.IO.Path.TrimEndingDirectorySeparator(Raw);
		return true;
	}
}
