namespace Pryts.Core.Agent;

using System.Text;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc($$"""
{{nameof(ISvcTitleGen)}} 的默認實現：用一次極短的模型請求把首輪對話壓成一句標題。

*何時生成*: 只在「首輪結束、標題仍為空」時做。標題一旦有了就不再呼叫模型，
故這個功能對整個會話只花一次請求。

*輸入限制*: 首條用戶訊息與前幾條助手回覆各截到 {{nameof(MaxPartChars)}} 字。
標題只需要「這段對話在談什麼」，不需要完整歷史；把整份日誌送進去反而更慢更貴。

*失敗即放棄*: 模型報錯、回空、超時都回 null，由呼叫方保留原標題。
標題是錦上添花，不該讓它影響主流程或留下半截資料。
""")]
public class SvcTitleGen : ISvcTitleGen {
	[Doc("會話事件來源；標題要讀首條用戶訊息與前幾條助手輸出。")]
	public ISessionStore Store { get; set; }

	[Doc("模型接入；標題也是一次普通的串流請求。")]
	public ILLM Llm { get; set; }

	[Doc("引擎配置；取默認模型名，也讓界面換模型後標題跟著換。")]
	public IAgentCfgSrc Cfg { get; set; }

	[Doc("標題的最大字數；超過就截斷。")]
	public static i32 MaxTitleChars => 20;

	[Doc("送進模型前，用戶訊息與助手輸出各自的最大字數。")]
	public static i32 MaxPartChars => 300;

	[Doc("生成標題的請求最多等這麼久；超時就放棄，不拖住整個輪次的收尾。")]
	public static TimeSpan Timeout => TimeSpan.FromSeconds(20);

	[Doc("建構子；三個依賴都不可為 null。")]
	public SvcTitleGen(ISessionStore Store, ILLM Llm, IAgentCfgSrc Cfg) {
		this.Store = Store;
		this.Llm = Llm;
		this.Cfg = Cfg;
	}

	[Doc("標題生成器的系統提示。要求只輸出標題本身，避免模型加解釋。")]
	public static str SystemPrompt => """
你是一個命名器。根據給出的對話開頭，用對話使用的語言取一個標題。

要求：
- 不超過二十個字。
- 只輸出標題本身，不要引號、不要句號、不要解釋。
- 要具體指向對話的主題，不要寫「關於程式設計」這種泛泛的話。
""";

	public async Task<str?> GenTitle(str SessId, CT Ct) {
		// 1: 已經有標題就不生成。空標題才是需要補的狀態。
		var Meta = await Store.Get(SessId, Ct);
		if (Meta is null || !str.IsNullOrWhiteSpace(Meta.Title)) {
			return null;
		}

		// 2: 單遍流式掃描（審查效-11）, 邊讀邊收, 不把整份日誌留在記憶體。
		//    數到第二個 TurnEnd 即停——「只認首輪」的判斷只需要這個計數,
		//    之後的日誌（可能很長）對標題毫無用處, 早停把讀取成本壓到最小。
		var TurnEnds = 0;
		str? FirstUser = null;
		var Replies = new List<str>(3);
		await foreach (var Ev in Store.Read(SessId, Ct)) {
			switch (Ev.Type) {
				case ESessEvType.TurnEnd:
					TurnEnds++;
					// 第二個 TurnEnd 出現即可判定「不是首輪」, 再讀下去沒有新信息。
					if (TurnEnds > 1) {
						return null;
					}
					break;
				case ESessEvType.UserMsg:
					FirstUser ??= Ev.Text;
					break;
				case ESessEvType.AssistantMsg:
					// 只留前三條有正文的助手回覆; 更多內容對標題沒有邊際價值。
					if (!str.IsNullOrWhiteSpace(Ev.Text) && Replies.Count < 3) {
						Replies.Add(Ev.Text!);
					}
					break;
				default:
					break;
			}
		}

		// 3: 只有圖片、沒有文字的輪次無從命名。
		if (str.IsNullOrWhiteSpace(FirstUser)) {
			return null;
		}

		var ReplyText = string.Join("\n", Replies);

		// 4: 組請求。工具清單留空：標題不需要工具。
		//    模型走三層回退（會話級優先於全域, 審查需-7）: 界面上選了模型,
		//    標題也應該用同一個; 取不到（全域也沒配）就放棄生成。
		var Model = ModelResolve.TryResolve(null, Meta, Cfg);
		if (Model is null) {
			return null;
		}
		var Payload = "用戶：\n" + Clip(FirstUser!)
			+ (str.IsNullOrWhiteSpace(ReplyText) ? "" : "\n\n助手：\n" + Clip(ReplyText));
		var Req = new LlmReq {
			Model = Model,
			Msgs = [
				new LlmMsg { Role = EMsgRole.System, Text = SystemPrompt },
				new LlmMsg { Role = EMsgRole.User, Text = Payload },
			],
			Tools = [],
		};

		// 5: 串流收集正文。任何失敗都回 null，不往外拋。
		var Sb = new StringBuilder();
		using var Cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
		Cts.CancelAfter(Timeout);
		try {
			await foreach (var Chunk in Llm.Stream(Req, Cts.Token)) {
				if (Chunk.Kind == ELlmChunk.Error) {
					AppLog.Warn($"會話 '{SessId}' 的標題生成失敗：{Chunk.ErrMsg}");
					return null;
				}
				if (Chunk.Kind == ELlmChunk.Text) {
					Sb.Append(Chunk.Text);
				}
				if (Chunk.Kind == ELlmChunk.Done) {
					break;
				}
			}
		}
		catch (OperationCanceledException) {
			// 超時或外部取消：放棄生成。
			return null;
		}
		// 串流沒給 Done 就結束（供應商實現不完整）時，已收到的正文仍然可用。

		// 6: 整理成一句可用的標題。整理後為空就當作生成失敗。
		var Title = Normalize(Sb.ToString());
		if (str.IsNullOrWhiteSpace(Title)) {
			return null;
		}

		// 7: 寫回中繼資料。不追加事件——標題不是模型可見的事實。
		Meta.Title = Title;
		await Store.UpdateMeta(Meta, Ct);
		return Title;
	}

	[Doc($$"""
	把模型輸出整理成標題：去掉引號與句末標點、壓成一行、截到 {{nameof(MaxTitleChars)}} 字。
	#Prm[{{nameof(Raw)}}][模型的原始輸出。]
	#Rtn[可用的標題；整理後為空時回空字串。]
	""")]
	public static str Normalize(str? Raw) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			return "";
		}
		// 1: 只取第一行非空內容：有些模型會多寫一行解釋。
		var Line = Raw
			.Replace("\r\n", "\n")
			.Split('\n')
			.FirstOrDefault(x => !str.IsNullOrWhiteSpace(x))?
			.Trim() ?? "";
		if (Line.Length == 0) {
			return "";
		}

		// 2: 去掉成對的引號（中英文）與開頭的列表符號。
		foreach (var Pair in new[] { ("「", "」"), ("《", "》"), ("\"", "\""), ("'", "'"), ("“", "”") }) {
			if (Line.Length >= 2 && Line.StartsWith(Pair.Item1, StringComparison.Ordinal)
				&& Line.EndsWith(Pair.Item2, StringComparison.Ordinal)) {
				Line = Line[Pair.Item1.Length..^Pair.Item2.Length].Trim();
			}
		}
		Line = Line.TrimStart('-', '*', '#', ' ').Trim();

		// 3: 去掉句末標點。標題不需要句號；不刪逗號，標題裡有逗號很正常。
		Line = Line.TrimEnd('。', '.', '！', '!', '？', '?', '：', ':');

		// 4: 截到上限。用字元邊界切，中文不會被切成半個。
		if (Line.Length > MaxTitleChars) {
			Line = Line[..MaxTitleChars].Trim();
		}
		return Line;
	}

	[Doc("把長文字截到指定字數；不修改原文。")]
	static str Clip(str Text) {
		return Text.Length <= MaxPartChars ? Text : Text[..MaxPartChars];
	}
}
