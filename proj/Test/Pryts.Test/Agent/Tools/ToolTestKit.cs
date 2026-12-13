namespace Pryts.Test.Agent.Tools;

using System.Text.Json.Nodes;
using Pryts.Core.Agent;
using Pryts.Core.Llm;
using Pryts.Core.Tools;

[Doc("""
工具測試的共用小工具：臨時目錄、工具上下文、參數 JSON 的組裝與呼叫。

*為何用臨時目錄*：測試會大量寫檔；寫進倉庫會污染工作樹，也會讓下一次執行的斷言
被上一次的殘留影響。每次用例各自建一個 `%TEMP%` 下的唯一目錄，結束就整個刪掉。

*為何用 {{nameof(JsonObject)}} 組參數*：Windows 路徑含反斜槓，
手寫 JSON 字符串很快就會被轉義搞錯；`JsonObject` 負責轉義。
""")]
public static class ToolTestKit {
	[Doc("組一份工具參數 JSON；值只允許 null、字串、布林、整數。")]
	public static str J(params (str Key, obj? Value)[] Pairs) {
		var O = new JsonObject();
		foreach (var (Key, Value) in Pairs) {
			O[Key] = Value switch {
				null => null,
				JsonNode N => N,
				str S => JsonValue.Create(S),
				bool B => JsonValue.Create(B),
				i32 I => JsonValue.Create(I),
				i64 L => JsonValue.Create(L),
				IEnumerable<str> A => new JsonArray(
					A.Select(One => (JsonNode?)JsonValue.Create(One)).ToArray()
				),
				_ => throw new ArgumentException(
					$"Unsupported test argument type: {Value.GetType()}", nameof(Pairs)
				),
			};
		}
		return O.ToJsonString();
	}

	[Doc("以指定權限與會話執行一次工具。")]
	public static Task<ToolOut> Run(
		ITool Tool
		,str ArgsJson
		,str Cwd
		,EPermMode Perm = EPermMode.Full
		,str SessId = "test-session"
	) {
		var Call = new ToolCall {
			Id = "call-1",
			Name = Tool.Def.Name,
			ArgsJson = ArgsJson,
		};
		var Ctx = new TestToolCtx {
			SessId = SessId,
			Cwd = Cwd,
			Perm = Perm,
		};
		return Tool.Run(Call, Ctx, CancellationToken.None);
	}

	[Doc("從溢出提示行取出 spill 檔的絕對路徑；找不到時回空串。")]
	public static str ExtractSpillPath(str Content) {
		const str Key = "完整內容見 ";
		var Start = Content.IndexOf(Key, StringComparison.Ordinal);
		if (Start < 0) {
			return "";
		}
		Start += Key.Length;
		var End = Content.IndexOf('（', Start);
		if (End < 0) {
			End = Content.IndexOf('\n', Start);
		}
		return End < 0
			? Content[Start..].Trim()
			: Content[Start..End].Trim();
	}

	[Doc("數輸出中有幾行檔案內容（排除以 `[` 開頭的提示行與空行）。")]
	public static i32 CountContentLines(str Content) {
		return Content
			.Split('\n', StringSplitOptions.RemoveEmptyEntries)
			.Count(Line => !Line.StartsWith('['));
	}
}

[Doc("測試用的工具上下文；三個成員都是可寫屬性，方便每個用例現搭。")]
public sealed class TestToolCtx : IToolCtx {
	[Doc("本次調用所屬的會話 id。")]
	public str SessId {get;set;} = "";

	[Doc("工作目錄絕對路徑。")]
	public str Cwd {get;set;} = "";

	[Doc("權限模式。")]
	public EPermMode Perm {get;set;}
}

[Doc("""
一次性臨時目錄；`Dispose` 時整棵刪除。

*刪不掉也不拋*：Windows 上檔案可能還被防毒或別的程序短暫持有；
清理失敗不該讓測試被判失敗，因為被測行為已經斷言過了。
""")]
public sealed class TempDir : IDisposable {
	[Doc("目錄的絕對路徑。")]
	public str Path {get;}

	[Doc("建立唯一目錄。")]
	public TempDir() {
		Path = System.IO.Path.Combine(
			System.IO.Path.GetTempPath()
			,"Pryts.Test.Agent.Tools"
			,Guid.NewGuid().ToString("N")
		);
		Directory.CreateDirectory(Path);
	}

	[Doc("把相對路徑接到臨時目錄下。")]
	public str P(str Rel) {
		return System.IO.Path.Combine(Path, Rel);
	}

	[Doc("遞歸刪除臨時目錄。")]
	public void Dispose() {
		try {
			if (Directory.Exists(Path)) {
				Directory.Delete(Path, recursive: true);
			}
		} catch (Exception ex) when (
			ex is IOException
			or UnauthorizedAccessException
		) {
			// 清理失敗不影響判定；留給作業系統的臨時目錄清理。
		}
	}
}
