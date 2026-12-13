//Impl: 聲明見 FakeMcpServer.cs。
namespace Pryts.Test.Agent.Mcp;

using System.Text;
using Pryts.Biz.Agent.Mcp;
using Pryts.Biz.Agent.Tools;

public partial class FakeMcpServer{
	[Doc("""
	假伺服器的協議行為。

	*為何自己抓 id*: 客戶端會併發多個請求, 回應必須帶對應的 id;
	用 sed 從請求行取 id 就夠, 不必真的解 JSON。
	""")]
	private const str ScriptText = """
		while IFS= read -r line; do
		  case "$line" in
		    *'"method":"initialize"'*)
		      id=$(printf '%s' "$line" | sed -n 's/.*"id":\([0-9]*\).*/\1/p')
		      printf '{"jsonrpc":"2.0","id":%s,"result":{"protocolVersion":"2024-11-05","capabilities":{"tools":{}},"serverInfo":{"name":"fake","version":"1.0.0"}}}\n' "$id"
		      ;;
		    *'"method":"notifications/initialized"'*)
		      ;;
		    *'"method":"tools/list"'*)
		      id=$(printf '%s' "$line" | sed -n 's/.*"id":\([0-9]*\).*/\1/p')
		      printf '{"jsonrpc":"2.0","id":%s,"result":{"tools":[{"name":"echo","description":"Echo text","inputSchema":{"type":"object","properties":{"text":{"type":"string"}},"required":["text"]}},{"name":"fail","description":"Always fails","inputSchema":{"type":"object","properties":{}}}]}}\n' "$id"
		      ;;
		    *'"method":"tools/call"'*)
		      id=$(printf '%s' "$line" | sed -n 's/.*"id":\([0-9]*\).*/\1/p')
		      printf '{"jsonrpc":"2.0","method":"notifications/message","params":{"level":"info","data":"called"}}\n'
		      case "$line" in
		        *'"name":"fail"'*)
		          printf '{"jsonrpc":"2.0","id":%s,"result":{"content":[{"type":"text","text":"boom"}],"isError":true}}\n' "$id" ;;
		        *)
		          printf '{"jsonrpc":"2.0","id":%s,"result":{"content":[{"type":"text","text":"echo:ok"}],"isError":false}}\n' "$id" ;;
		      esac
		      ;;
		    *)
		      ;;
		  esac
		done
		""";

	public partial FakeMcpServer(str Name){
		Dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pryts-mcp-" + Guid.NewGuid().ToString("N"));
		System.IO.Directory.CreateDirectory(Dir);
		ScriptPath = System.IO.Path.Combine(Dir, "server.sh");
		// 一律用 LF: bash 看到 CR 會把 `\r` 當成命令的一部分而失敗。
		File.WriteAllText(ScriptPath, ScriptText.Replace("\r\n", "\n"), new UTF8Encoding(false));

		Cfg = new McpServerCfg{
			Name = Name,
			Command = BashPath(),
			Args = [ScriptPath],
		};
	}

	public partial ValueTask DisposeAsync(){
		try{
			if(System.IO.Directory.Exists(Dir)){
				System.IO.Directory.Delete(Dir, recursive: true);
			}
		} catch(Exception Ex) when (Ex is IOException or UnauthorizedAccessException){
			// 進程還沒放開檔案時刪不掉; 臨時目錄交給作業系統清理即可。
		}
		return ValueTask.CompletedTask;
	}

	public static partial str BashPath(){
		if(!BashLocator.TryFind(out var Bash, out var Err)){
			throw new InvalidOperationException(Err);
		}
		return Bash;
	}
}
