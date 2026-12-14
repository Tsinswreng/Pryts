//Impl: 聲明見 SvcMcpClient.cs。
namespace Pryts.Biz.Agent.Mcp;

using System.Text;
using System.Text.Json;
using Pryts.Biz.Agent.Tools;
using Pryts.Core;
using Pryts.Core.Tools;

public partial class SvcMcpClient{
	[Doc("通知最多保留的條數。")]
	private const i32 MaxNotifications = 200;

	public partial SvcMcpClient(McpServerCfg Cfg){
		this.Cfg = Cfg;
		Opt = new OptMcp();
		Transport = new McpStdioTransport(Cfg, Opt);
	}

	public partial SvcMcpClient(McpServerCfg Cfg, OptMcp? Opt, McpStdioTransport? Transport){
		this.Cfg = Cfg;
		this.Opt = Opt ?? new OptMcp();
		this.Transport = Transport ?? new McpStdioTransport(Cfg, this.Opt);
	}

	public partial async Task StartAsync(CT Ct){
		try{
			// 1: 起子進程並先開讀取迴圈: initialize 的回應也要有人分派。
			await Transport.StartAsync(Ct).ConfigureAwait(false);
			_ReadLoop = Task.Run(ReadLoopAsync, CancellationToken.None);

			// 2: 握手。版本不符只記錄警告: 多數伺服器向下相容, 沒必要因此拒絕連線。
			var InitParams = McpJsonRpc.MkInitializeParams(Opt.ClientName, Opt.ClientVersion);
			using(var Resp = await RequestAsync("initialize", InitParams, Ct).ConfigureAwait(false)){
				var Result = GetResult(Resp);
				var Version = ReadStr(Result, "protocolVersion");
				if(!str.Equals(Version, McpJsonRpc.ProtocolVersion, StringComparison.Ordinal)){
					RecordNotification(
						$"[warning] server `{Cfg.Name}` negotiated protocol `{Version}`; "
						+ $"client speaks `{McpJsonRpc.ProtocolVersion}`"
					);
				}
			}

			// 3: 協議要求握手後補一條通知, 否則部分伺服器不處理後續請求。
			await Transport
				.WriteLineAsync(McpJsonRpc.MkNotification("notifications/initialized", null), Ct)
				.ConfigureAwait(false);
		} catch(Exception Ex) when (Ex is McpErr or TimeoutException){
			await DisposeAsync().ConfigureAwait(false);
			throw new McpErr(
				$"MCP server `{Cfg.Name}` failed to initialize: {Ex.Message}{MkStderrSuffix(StderrTail)}", Ex
			);
		}
	}

	public partial async Task<IList<McpToolInfo>> ListToolsAsync(CT Ct){
		var Tools = new List<McpToolInfo>();
		str? Cursor = null;

		// 供應商可以用 nextCursor 分頁; 一直要到沒有下一頁為止。
		do{
			var Params = McpJsonRpc.MkListToolsParams(Cursor);
			using var Resp = await RequestAsync("tools/list", Params, Ct).ConfigureAwait(false);
			var Result = GetResult(Resp);

			if(Result.TryGetProperty("tools", out var Arr) && Arr.ValueKind == JsonValueKind.Array){
				foreach(var Item in Arr.EnumerateArray()){
					if(Item.ValueKind != JsonValueKind.Object){
						continue;
					}
					var Name = ReadStr(Item, "name") ?? "";
					if(Name.Length == 0){
						// 沒有名字的工具呼叫不到, 靜默跳過會讓模型以為工具不存在。
						RecordNotification($"[warning] server `{Cfg.Name}` returned a tool without a name");
						continue;
					}
					Tools.Add(new McpToolInfo{
						Name = Name,
						Description = ReadStr(Item, "description") ?? "",
						// Schema 原樣透傳: 伺服器已經給了模型要看的形狀, 本層不重寫。
						InputSchemaJson = Item.TryGetProperty("inputSchema", out var Schema)
							? Schema.GetRawText()
							: "{\"type\":\"object\",\"properties\":{}}",
					});
				}
			}
			Cursor = ReadStr(Result, "nextCursor");
		} while(!str.IsNullOrEmpty(Cursor));

		return Tools;
	}

	public partial async Task<ToolOut> CallToolAsync(str ToolName, str ArgsJson, CT Ct){
		// 1: 參數先驗成 JSON 物件。不是物件時直接回工具錯誤, 不必驚動伺服器。
		var Args = str.IsNullOrWhiteSpace(ArgsJson) ? "{}" : ArgsJson;
		try{
			using var Doc = JsonDocument.Parse(Args);
			if(Doc.RootElement.ValueKind != JsonValueKind.Object){
				return ToolOuts.Err(
					$"Arguments for MCP tool `{ToolName}` must be a JSON object, but got {Doc.RootElement.ValueKind}."
				);
			}
		} catch(JsonException Ex){
			return ToolOuts.Err($"Arguments for MCP tool `{ToolName}` are not valid JSON: {Ex.Message}");
		}

		// 2: 發請求並把 content 陣列的文字項接起來。
		try{
			var Params = McpJsonRpc.MkCallToolParams(ToolName, Args);
			using var Resp = await RequestAsync("tools/call", Params, Ct).ConfigureAwait(false);
			var Result = GetResult(Resp);
			var IsError = Result.TryGetProperty("isError", out var Er) && Er.ValueKind == JsonValueKind.True;

			var Sb = new StringBuilder();
			if(Result.TryGetProperty("content", out var Content) && Content.ValueKind == JsonValueKind.Array){
				foreach(var Item in Content.EnumerateArray()){
					if(Item.ValueKind != JsonValueKind.Object){
						continue;
					}
					if(Sb.Length > 0){
						Sb.Append('\n');
					}
					var Type = ReadStr(Item, "type");
					if(str.Equals(Type, "text", StringComparison.Ordinal)){
						Sb.Append(ReadStr(Item, "text") ?? "");
					} else {
						// 非文字內容(圖片、資源)只留型別: 整段 base64 塞進上下文只是浪費。
						Sb.Append($"[{Type ?? "unknown"} content omitted]");
					}
				}
			}
			var Text = Sb.ToString();
			return IsError ? ToolOuts.Err(Text) : ToolOuts.Ok(Text);
		} catch(McpErr Ex){
			return ToolOuts.Err($"MCP tool `{ToolName}` failed: {Ex.Message}");
		}
	}

	public partial async ValueTask DisposeAsync(){
		// 1: 先關子進程, 讀取迴圈會因此結束。
		await Transport.DisposeAsync().ConfigureAwait(false);
		FailAllPending($"MCP server `{Cfg.Name}` was disposed.");

		// 2: 等讀取迴圈收尾; 它的例外已經在內部吞掉, 這裡只等完工。
		if(_ReadLoop is not null){
			try{
				await _ReadLoop.ConfigureAwait(false);
			} catch(Exception Ex) when (Ex is OperationCanceledException or ObjectDisposedException){
				// 關閉過程中斷讀取是預期行為。
			}
			_ReadLoop = null;
		}
	}

	private partial async Task ReadLoopAsync(){
		try{
			while(true){
				// 取消由關閉子進程達成, 不用 CT: 讀取迴圈要活到進程真的結束。
				var Line = await Transport.ReadLineAsync(CancellationToken.None).ConfigureAwait(false);
				if(Line is null){
					break;
				}
				if(Line.Length == 0){
					continue;
				}
				OnLine(Line);
			}
		} catch(OperationCanceledException){
			// 關閉時中斷讀取是預期行為; 不記成失敗。
		} catch(Exception Ex){
			// 任何其他例外都必須在此收掉: 這是 detached 任務, 往上拋只會變成未觀察任務,
			// 而等待中的請求只會看到逾時, 真正原因查不到。
			Failure = new McpErr(
				$"MCP server `{Cfg.Name}` read loop failed: {Ex.Message}", Ex
			);
			AppLog.Error(Ex, $"MCP server `{Cfg.Name}` read loop failed.");
		} finally{
			// 讓所有等待中的請求立刻失敗, 而不是等逾時; 訊息帶上真正原因。
			FailAllPending(
				Failure?.Message ?? $"MCP server `{Cfg.Name}` closed the connection."
			);
		}
	}

	private partial void OnLine(str Line){
		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Line);
		} catch(JsonException){
			RecordNotification($"[malformed] {Line}");
			return;
		}

		var Root = Doc.RootElement;
		if(Root.ValueKind != JsonValueKind.Object){
			Doc.Dispose();
			RecordNotification($"[malformed] {Line}");
			return;
		}

		var HasId = Root.TryGetProperty("id", out var IdEl) && IdEl.ValueKind == JsonValueKind.Number;
		var Method = ReadStr(Root, "method");

		// 1: 帶 method 的是通知(沒有 id)或伺服器發來的請求(有 id)。
		if(!str.IsNullOrEmpty(Method)){
			if(!HasId){
				RecordNotification(Line);
				Doc.Dispose();
				return;
			}
			// 伺服器反過來要我們做事: 本客戶端只提供工具, 誠實回 MethodNotFound。
			var ServerReqId = IdEl.GetInt64();
			Doc.Dispose();
			_ = RespondUnsupportedAsync(ServerReqId, Method);
			return;
		}

		// 2: 其餘都應該是回應; 對不上 id 的回應直接丟掉(多半是逾時之後才到的)。
		if(!HasId){
			Doc.Dispose();
			RecordNotification($"[unexpected] {Line}");
			return;
		}
		var Id = IdEl.GetInt64();
		if(_Pending.TryRemove(Id, out var Tcs)){
			// TrySetResult 失敗代表呼叫方已經取消/逾時, 文件由本層負責釋放。
			if(!Tcs.TrySetResult(Doc)){
				Doc.Dispose();
			}
		} else {
			Doc.Dispose();
		}
	}

	private partial async Task<JsonDocument> RequestAsync(str Method, str? ParamsJson, CT Ct){
		var Id = Interlocked.Increment(ref _NextId);
		var Tcs = new TaskCompletionSource<JsonDocument>(TaskCreationOptions.RunContinuationsAsynchronously);
		_Pending[Id] = Tcs;
		try{
			await Transport
				.WriteLineAsync(McpJsonRpc.MkRequest(Id, Method, ParamsJson), Ct)
				.ConfigureAwait(false);
			return await Tcs.Task.WaitAsync(Opt.RequestTimeout, Ct).ConfigureAwait(false);
		} catch(TimeoutException Ex){
			throw new McpErr(
				$"MCP request `{Method}` to `{Cfg.Name}` timed out after {Opt.RequestTimeout}.", Ex
			);
		} finally{
			_Pending.TryRemove(Id, out _);
		}
	}

	private partial async Task RespondUnsupportedAsync(i64 Id, str Method){
		try{
			await Transport
				.WriteLineAsync(
					McpJsonRpc.MkErrorResponse(Id, McpJsonRpc.MethodNotFound, $"Method `{Method}` is not supported by this client.")
					,CancellationToken.None
				)
				.ConfigureAwait(false);
		} catch(Exception Ex) when (
			Ex is McpErr or IOException or ObjectDisposedException or OperationCanceledException
		){
			// 連線已經斷了, 沒必要再回報; 這條路徑本來就是「盡力而為」。
		}
	}

	private partial void FailAllPending(str Message){
		foreach(var Kv in _Pending){
			if(_Pending.TryRemove(Kv.Key, out var Tcs)){
				Tcs.TrySetException(new McpErr(Message));
			}
		}
	}

	private static partial JsonElement GetResult(JsonDocument Doc){
		var Root = Doc.RootElement;
		if(Root.TryGetProperty("error", out var Err) && Err.ValueKind == JsonValueKind.Object){
			var Code = Err.TryGetProperty("code", out var C) && C.ValueKind == JsonValueKind.Number
				? C.GetInt32()
				: -32603;
			var Msg = ReadStr(Err, "message") ?? "unknown error";
			throw new McpErr(Code, Msg);
		}
		if(!Root.TryGetProperty("result", out var Result)){
			throw new McpErr("MCP response has neither `result` nor `error`.");
		}
		return Result;
	}

	private static partial str? ReadStr(JsonElement Obj, str Name){
		if(Obj.ValueKind != JsonValueKind.Object){
			return null;
		}
		if(!Obj.TryGetProperty(Name, out var El) || El.ValueKind != JsonValueKind.String){
			return null;
		}
		return El.GetString();
	}

	private partial void RecordNotification(str Line){
		lock(Notifications){
			Notifications.Add(Line);
			while(Notifications.Count > MaxNotifications){
				Notifications.RemoveAt(0);
			}
		}
	}

	private static partial str MkStderrSuffix(str Tail){
		if(str.IsNullOrWhiteSpace(Tail)){
			return "";
		}
		return "\n--- server stderr ---\n" + Tail;
	}
}
