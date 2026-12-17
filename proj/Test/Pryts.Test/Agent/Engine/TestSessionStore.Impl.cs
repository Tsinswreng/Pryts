using System.Text;
using Pryts.Biz.Agent.Session;
using Pryts.Core.Llm;
using Pryts.Core.Session;
using Tsinswreng.CsTreeTest;

namespace Pryts.Test.Agent.Engine;

// 實現文件：只放 TestSessionStore 分片的實現，聲明見 TestSessionStore.cs。

public partial class TestAgentEngine {
	public partial void RegisterSessionStore() {
		// 用例名即節點名，取函數名保證報告裏的名字與代碼裏的函數是同一個詞。
		this.AddTestCase(nameof(Store_CreateThenRead_RoundTrip), Store_CreateThenRead_RoundTrip!);
		this.AddTestCase(nameof(Store_List_OrderedByUpdatedAtDesc), Store_List_OrderedByUpdatedAtDesc!);
		this.AddTestCase(nameof(Store_Attachments_RoundTrip), Store_Attachments_RoundTrip!);
		this.AddTestCase(nameof(Store_Read_StopsAtTornTail), Store_Read_StopsAtTornTail!);
		this.AddTestCase(nameof(Store_Delete_RemovesEverything), Store_Delete_RemovesEverything!);
		this.AddTestCase(nameof(Store_Delete_RejectsNonUlid), Store_Delete_RejectsNonUlid!);
		this.AddTestCase(nameof(Store_Delete_MissingIsNoop), Store_Delete_MissingIsNoop!);
	}

	public partial async Task<nil> Store_CreateThenRead_RoundTrip(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();

		// 1: 建會話並寫兩條事件。
		var Meta = await Env.Store.Create(new SessMeta {
			Cwd = Env.Cwd,
			Title = "測試會話",
			Model = "fake-model",
		}, CT.None);
		T(!str.IsNullOrWhiteSpace(Meta.Id), "建立後應有 id");
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("你好"), CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.AssistantMsg("收到", null, "fake-model"), CT.None);

		// 2: 換一個存儲實例讀同一份目錄，模擬「重啟後恢復」。
		var Store2 = new SvcSessionStore(Env.BaseDirMgr);
		var Got = await Store2.Get(Meta.Id, CT.None);
		T(Got is not null, "恢復後應能讀到中繼資料");
		T(Got!.Cwd == Env.Cwd, $"Cwd 應為 {Env.Cwd}，實際 {Got.Cwd}");
		T(Got.Title == "測試會話", "標題應保留");
		T(Got.Model == "fake-model", "模型應保留");

		var Evs = await EngineTestKit.ReadAll(Store2, Meta.Id);
		T(Evs.Count == 3, $"應有 3 條事件（SessMeta+UserMsg+AssistantMsg），實際 {Evs.Count}");
		T(
			EngineTestKit.TypeSeq(Evs) == "SessMeta,UserMsg,AssistantMsg",
			$"事件順序不對：{EngineTestKit.TypeSeq(Evs)}"
		);
		T(Evs[1].Text == "你好", "用戶訊息正文應原樣保留");
		T(Evs[2].Text == "收到", "助手訊息正文應原樣保留");

		// 3: 不存在的會話：Get 回 null、Read 回空序列，不拋。
		T(await Store2.Get("NO_SUCH_SESSION", CT.None) is null, "不存在的會話應回 null");
		var Empty = await EngineTestKit.ReadAll(Store2, "NO_SUCH_SESSION");
		T(Empty.Count == 0, "不存在的會話應讀出空序列");
		return NIL;
	}

	public partial async Task<nil> Store_List_OrderedByUpdatedAtDesc(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();

		// 1: 依次建立三個會話，再按 A、B、C 的順序追加事件，故最近活動是 C。
		var A = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var B = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		var C = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 時間戳是毫秒；每個追加之間停一下，避免三個會話落在同一毫秒裡比不出先後。
		await Env.Store.Append(A.Id, SessEvMk.UserMsg("a"), CT.None);
		await Task.Delay(15);
		await Env.Store.Append(B.Id, SessEvMk.UserMsg("b"), CT.None);
		await Task.Delay(15);
		await Env.Store.Append(C.Id, SessEvMk.UserMsg("c"), CT.None);

		var List = await Env.Store.List(CT.None);
		T(List.Count == 3, $"應列出 3 個會話，實際 {List.Count}");
		T(List[0].Id == C.Id, "最近活動的會話應排最前");
		T(List[1].Id == B.Id, "次新的會話應排第二");
		T(List[2].Id == A.Id, "最早的會話應排最後");
		return NIL;
	}

	public partial async Task<nil> Store_Attachments_RoundTrip(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 1: 寫一張假圖片。內容用 ASCII 就足以驗證「原樣讀回」。
		var Original = "hello-image-bytes";
		var In = new List<ImgIn> {
			new() { MediaType = "image/png", Base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(Original)) },
		};
		var Refs = await Env.Store.AppendAttachments(Meta.Id, In, CT.None);
		T(Refs.Count == 1, "應回傳一份引用");
		T(Refs[0].RelPath.StartsWith("attachments/", StringComparison.Ordinal), $"引用應是相對會話目錄的路徑，實際 {Refs[0].RelPath}");
		T(!Refs[0].RelPath.Contains(Env.BaseDir, StringComparison.Ordinal), "引用不得包含絕對路徑");
		T(Refs[0].SizeBytes == Original.Length, $"大小應為 {Original.Length}，實際 {Refs[0].SizeBytes}");

		// 2: 按引用讀回，內容與型別都應一致。
		var Back = await Env.Store.ReadAttachment(Meta.Id, Refs[0], CT.None);
		T(Back.MediaType == "image/png", "MIME 型別應保留");
		T(
			Back.Base64 == Convert.ToBase64String(Encoding.UTF8.GetBytes(Original)),
			"讀回的內容應與原始一致"
		);

		// 3: 把引用放進 UserMsg 事件，歷史投影應把圖片還原出來。
		var Ev = SessEvMk.UserMsg("看這張圖");
		Ev.Attachments = Refs;
		await Env.Store.Append(Meta.Id, Ev, CT.None);

		var Hist = await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		T(Hist.Count == 1, $"應投影出 1 條訊息，實際 {Hist.Count}");
		T(Hist[0].Images is { Count: 1 }, "投影出的用戶訊息應帶 1 張圖片");
		var Imgs = Hist[0].Images!;
		T(Imgs[0].MediaType == "image/png", "投影出的圖片型別應一致");
		T(Imgs[0].Base64 == Back.Base64, "投影出的圖片內容應一致");

		// 4: 檔案被刪掉時必須明確失敗，不能靜默丟圖。
		File.Delete(Path.Combine(Env.Store.SessDir(Meta.Id), Refs[0].RelPath.Replace('/', Path.DirectorySeparatorChar)));
		var Threw = false;
		try {
			await Env.PromptBuilder.BuildHistory(Meta.Id, CT.None);
		}
		catch (FileNotFoundException) {
			Threw = true;
		}
		T(Threw, "附件缺失時投影應拋 FileNotFoundException");
		return NIL;
	}

	public partial async Task<nil> Store_Read_StopsAtTornTail(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("完整的一行"), CT.None);

		// 模擬「寫到一半就崩了」：追加一段沒有換行、也不是合法 JSON 的尾巴。
		await File.AppendAllTextAsync(Env.Store.EvPath(Meta.Id), "{\"Id\":\"broken\"", CT.None);

		var Evs = await EngineTestKit.ReadAll(Env.Store, Meta.Id);
		T(Evs.Count == 2, $"殘行應被跳過，前面的事件仍應讀出；實際 {Evs.Count} 條：{EngineTestKit.TypeSeq(Evs)}");
		T(EngineTestKit.TypeSeq(Evs) == "SessMeta,UserMsg", "殘行之前的事件應完整");
		return NIL;
	}
}


public partial class TestAgentEngine {
	public partial async Task<nil> Store_Delete_RemovesEverything(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Append(Meta.Id, SessEvMk.UserMsg("會被刪掉"), CT.None);

		// 1: 造出附件與溢出目錄，確認刪除是整棵樹。
		var Refs = await Env.Store.AppendAttachments(
			Meta.Id, [new ImgIn { MediaType = "image/png", Base64 = "aGVsbG8=" }], CT.None
		);
		var Dir = Env.Store.SessDir(Meta.Id);
		var Att = Path.Combine(Dir, Refs[0].RelPath.Replace('/', Path.DirectorySeparatorChar));
		T(File.Exists(Att), "附件應先落盤");
		var Spill = Path.Combine(Dir, "spill");
		Directory.CreateDirectory(Spill);
		File.WriteAllText(Path.Combine(Spill, "big.txt"), "溢出內容");

		// 2: 刪除後 List／Get 立刻看不到，目錄與檔案都不在。
		await Env.Store.Delete(Meta.Id, CT.None);
		T(await Env.Store.Get(Meta.Id, CT.None) is null, "刪除後 Get 應回 null");
		T((await Env.Store.List(CT.None)).Count == 0, "刪除後 List 應看不到該會話");
		T(!Directory.Exists(Dir), "會話目錄應整個消失");
		T(!File.Exists(Att), "附件應被刪");
		T(!File.Exists(Path.Combine(Spill, "big.txt")), "溢出檔應被刪");
		return NIL;
	}

	public partial async Task<nil> Store_Delete_RejectsNonUlid(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);

		// 1: 各種不是 ULID 的輸入都要被拒，包含路徑穿越。
		//    拒絕方式是鍵化異常(KeysErr.Agent.EmptySessId__); TypedErr 的 Message 爲空,
		//    以 ITypedErrView 的 Key 斷言。
		foreach (var Bad in new[] { "s1", "../" + Meta.Id, Meta.Id + "/../../x", "01ARZ3NDEKTSV4RRFFQ69G5FAU" }) {
			var Threw = false;
			try {
				await Env.Store.Delete(Bad, CT.None);
			}
			catch (Exception Ex) when (
				Ex is Tsinswreng.CsErr.ITypedErrView View && View.Key.Contains("EmptySessId")
			) {
				Threw = true;
			}
			T(Threw, $"應拒絕非 ULID 的 id：'{Bad}'");
		}

		// 2: 被拒的刪除不能動到既有會話。
		T(await Env.Store.Get(Meta.Id, CT.None) is not null, "既有會話不該被誤刪");
		return NIL;
	}

	public partial async Task<nil> Store_Delete_MissingIsNoop(obj? O) {
		var T = Assert.IsTrue;
		using var Env = EngineTestKit.MkEnv();
		var Meta = await Env.Store.Create(new SessMeta { Cwd = Env.Cwd }, CT.None);
		await Env.Store.Delete(Meta.Id, CT.None);

		// 已經刪掉再刪一次：不拋，視為已經達成目標。
		var Threw = false;
		try {
			await Env.Store.Delete(Meta.Id, CT.None);
		}
		catch (Exception) {
			Threw = true;
		}
		T(!Threw, "重複刪除應該是空操作");
		return NIL;
	}
}
