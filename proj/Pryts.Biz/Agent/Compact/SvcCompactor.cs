namespace Pryts.Biz.Agent.Compact;

using System.Text;
using Pryts.Core;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Pryts.Biz.Agent.Prompt;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(ICompactor)}} 的默認實現：按「字元數 ÷ 4」估算 token，超過閾值就讓模型把歷史壓成摘要。

*何時壓*: 每次 {{nameof(SvcCompactor.MaybeCompact)}} 都重新估算一次，不緩存估算結果。
估算只需掃一遍訊息，代價遠小於一次模型請求；緩存反而會在每次追加事件後失效。

*壓縮的語義*（照 dsh 的規則）:
1. 追加一條 {{nameof(ESessEvType.Compact)}} 事件，正文是摘要。
2. 投影歷史時，最後一條 Compact 之前的訊息全部由摘要取代（見 SessEvProjector）。
3. 事件不刪不改，故壓縮前後都能從日誌重建；「模型仍知道被壓縮過」由摘要訊息的前綴保證。

*為何估算不含系統提示*: 歷史是唯一會無界增長的東西；系統提示每一步都重建，
且說明檔本身有 32KB 硬上限，佔用有界且可預見。把它算進閾值只會讓觸發點隨配置漂移。

*呼叫時機*: 由循環在「開新一輪之前」呼叫，不要在步驟中間壓——那會把本輪剛產生的
工具交換壓掉，模型下一步就看不到自己剛剛做了什麼。
""")]
public class SvcCompactor : ICompactor {
	[Doc("""
	估算 token 時，每張圖片折算的字元數。

	*為何要固定值*: 圖片不經過文字，沒有可數的字元；但完全不計的話，
	貼幾張圖就能讓估算永遠不觸發壓縮。取 4000 字元(約 1000 token)是一個保守的固定成本——
	各供應商對圖片的計價差異很大，這裡只需要「有圖就會往閾值靠」的單調性，不需要精確。
	""")]
	public const i32 ImageCharsCost = 4000;

	[Doc("會話事件來源；壓縮要讀全量歷史，並追加 Compact 事件。")]
	public ISessionStore Store { get; set; }

	[Doc("模型接入；摘要由它生成，不另接一條不走串流的旁路。")]
	public ILLM Llm { get; set; }

	[Doc("引擎配置；閾值與模型名都從這裡取，故界面改配置後下一次判斷即生效。")]
	public IAgentCfgSrc Cfg { get; set; }

	[Doc("建構子；三個依賴都不可為 null。")]
	public SvcCompactor(ISessionStore Store, ILLM Llm, IAgentCfgSrc Cfg) {
		this.Store = Store;
		this.Llm = Llm;
		this.Cfg = Cfg;
	}

	public async Task<bool> MaybeCompact(str SessId, CT Ct) {
		// 1: 讀全量事件並投影成訊息，估一次 token。
		//    投影與提示詞組裝共用同一份規則，故「估算的歷史」與「送給模型的歷史」是同一份東西。
		var Msgs = await LoadMsgsAsync(SessId, Ct);
		// 2: 未超過閾值就什麼都不做。空歷史沒什麼可壓，也走這條。
		if (EstimateTokens(Msgs) <= Cfg.Cur.CompactThreshold) {
			return false;
		}

		// 3: 已經判定要壓，就直接走「無視閾值」那條入口：
		//    摘要生成、空摘要處理、追加事件都只有一份，不在這裡再抄一遍。
		return await ForceCompact(SessId, Ct);
	}

	public async Task<bool> ForceCompact(str SessId, CT Ct) {
		// 1: 重新讀歷史。呼叫方（例如 `/compact`）可能剛追加了事件，故不共用 MaybeCompact 的結果。
		var Msgs = await LoadMsgsAsync(SessId, Ct);

		// 2: 歷史太短就沒有可壓的東西：只有一條訊息時，摘要只是把原文換成更短的轉述。
		if (Msgs.Count < 2) {
			return false;
		}

		// 3: 生成摘要。摘要請求本身也要有上限，否則歷史越長、摘要請求越容易先撐爆上下文。
		var Summary = await Summarize(Msgs, Ct);
		if (str.IsNullOrWhiteSpace(Summary)) {
			// 模型沒吐出任何摘要時不追加事件：追加一條空摘要等於把整段歷史刪掉。
			AppLog.Warn($"會話 '{SessId}' 的壓縮摘要為空，本次不追加 Compact 事件。");
			return false;
		}

		// 4: 追加事件即完成壓縮；不需要改寫既有事件。
		await Store.Append(SessId, SessEvMk.CompactEv(Summary), Ct);
		return true;
	}

	[Doc("""
	讀全量事件並投影成模型訊息。
	*為何要抽出來*: 兩個入口都要同一份「估算／加壓」的輸入，各自重讀一次比共用一份過期資料安全。
	""")]
	async Task<IList<LlmMsg>> LoadMsgsAsync(str SessId, CT Ct) {
		var Evs = new List<SessEv>();
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			Evs.Add(Ev);
		}
		return await SessEvProjector.Project(Evs, Store, SessId, Ct);
	}

	[Doc($$"""
	按「字元數 ÷ 4」估算訊息清單的 token 數。

	#Prm[{{nameof(Msgs)}}][要估算的訊息。]
	#Rtn[估算值；向上取整，故再短的歷史也不會被估成 0 而永遠不觸發。]
	""")]
	public static i64 EstimateTokens(IList<LlmMsg> Msgs) {
		var Chars = 0L;
		foreach (var M in Msgs) {
			// 只算真正送給供應商的內容：思考內容一般不回放，故不計入。
			Chars += (M.Text ?? "").Length;
			Chars += (M.ToolContent ?? "").Length;
			if (M.ToolCalls is { Count: > 0 }) {
				foreach (var C in M.ToolCalls) {
					Chars += C.Name.Length + (C.ArgsJson ?? "").Length;
				}
			}
			// 圖片以附件形式存在，估算時按固定成本計，避免幾張圖讓判斷完全不觸發。
			if (M.Images is { Count: > 0 }) {
				Chars += M.Images.Count * ImageCharsCost;
			}
		}
		return (Chars + 3) / 4;
	}

	[Doc("呼叫模型生成摘要；串流只取正文，Error 片段轉成例外。")]
	async Task<str> Summarize(IList<LlmMsg> Msgs, CT Ct) {
		// 1: 把訊息渲染成文字。摘要只需要內容，不需要工具調用的結構。
		//    上限取閾值的字元等價值：寧可摘要只看最近的部分，也不要摘要請求先超長。
		var MaxChars = Math.Max(4096, Cfg.Cur.CompactThreshold * 4);
		var Transcript = SessEvProjector.RenderForSummary(Msgs, MaxChars);

		// 摘要提示詞可由配置覆寫；空串表示用引擎內建的那一份。
		// 這是「換摘要風格／語言」的入口，不動摘要的輸入與追加事件的流程。
		var SysPrompt = str.IsNullOrWhiteSpace(Cfg.Cur.CompactPrompt)
			? SummarySystemPrompt
			: Cfg.Cur.CompactPrompt;
		var Req = new LlmReq {
			Model = Cfg.Cur.Model,
			Msgs = [
				new LlmMsg { Role = EMsgRole.System, Text = SysPrompt },
				new LlmMsg { Role = EMsgRole.User, Text = Transcript },
			],
			// 摘要不調工具：它只是把已有內容重寫成更短的文字。
			Tools = [],
		};

		// 2: 串流收集正文。取消照樣往外拋，由上層把本輪記成 cancelled。
		var Sb = new StringBuilder();
		await foreach (var Chunk in Llm.Stream(Req, Ct)) {
			switch (Chunk.Kind) {
				case ELlmChunk.Text:
					Sb.Append(Chunk.Text);
					break;
				case ELlmChunk.Error:
					throw new InvalidOperationException(
						Todo.I18n("生成壓縮摘要失敗：") + (Chunk.ErrMsg ?? "")
					);
				case ELlmChunk.Done:
					return Sb.ToString().Trim();
				default:
					// Thinking／ToolCallDelta／Usage 對摘要沒有用。
					break;
			}
		}
		// 串流沒給 Done 就結束：供應商實現不完整，但已收到的正文仍可用。
		return Sb.ToString().Trim();
	}

	[Doc("摘要器的系統提示。要求保留可執行的事實，而不是寫成一篇泛泛的概述。")]
	public static str SummarySystemPrompt => """
你是對話摘要器。把提供的對話歷史壓縮成一份可供後續工作直接使用的摘要。

要保留：
- 用戶的目標、約束與偏好。
- 已經做出的決定，以及被否決的方案與原因。
- 已建立、修改、刪除的檔案與路徑；已執行過的關鍵命令與結果。
- 尚未完成的待辦、已知的風險與未解的問題。
- 影響後續判斷的事實、數字、名稱。

不要：
- 編造歷史中沒有出現的內容。
- 寫成客套的概述或評論。
- 保留逐步的思考過程與寒暄。

直接輸出摘要正文，不要前言、不要標題以外的裝飾。
""";
}
