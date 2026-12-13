//Impl: 聲明見 SvcMcpCfgSrc.cs。
namespace Pryts.Biz.LocalClient.Infra.Cfg;

using System.Text.Json;
using Pryts.Biz.Agent.Mcp;
using Pryts.Client.Infra.Cfg;
using Pryts.Core;
using Tsinswreng.CsCfg;

public partial class SvcMcpCfgSrc{
	public partial SvcMcpCfgSrc(ICfgReader Cfg){
		this.Cfg = Cfg;
	}

	public partial IList<McpServerCfg> Servers{
		get{
			var Result = new List<McpServerCfg>();
			lock(Warnings){
				Warnings.Clear();
			}

			// 1: 空值等於「不掛任何 MCP 伺服器」, 不是錯誤。
			var Json = Cfg.Get(KeysAppCfg.McpServers);
			if(str.IsNullOrWhiteSpace(Json)){
				return Result;
			}

			// 2: 解析。壞 JSON 只警告: MCP 是加值功能, 不該讓應用起不來。
			JsonDocument Doc;
			try{
				Doc = JsonDocument.Parse(Json);
			} catch(JsonException Ex){
				Warn(
					$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.McpServers)}` is not valid JSON: {Ex.Message}; "
					+ "no MCP servers loaded."
				);
				return Result;
			}

			using(Doc){
				var Root = Doc.RootElement;
				if(Root.ValueKind != JsonValueKind.Array){
					Warn(
						$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.McpServers)}` must be a JSON array, "
						+ $"but got {Root.ValueKind}; no MCP servers loaded."
					);
					return Result;
				}

				foreach(var Item in Root.EnumerateArray()){
					// 3: 非物件的項目跳過並警告; 不要讓一個手滑的逗號毀掉整份清單。
					if(Item.ValueKind != JsonValueKind.Object){
						Warn($"MCP server entry is not a JSON object (got {Item.ValueKind}); skipped.");
						continue;
					}

					var Server = new McpServerCfg{
						Name = ReadStr(Item, "name") ?? "",
						Command = ReadStr(Item, "command") ?? "",
						Cwd = ReadStr(Item, "cwd"),
					};

					// 4: 可選欄位型別不對時當沒給, 由宿主在載入時統一跳過缺 name／command 的項目。
					if(Item.TryGetProperty("args", out var Args) && Args.ValueKind == JsonValueKind.Array){
						foreach(var Arg in Args.EnumerateArray()){
							if(Arg.ValueKind == JsonValueKind.String){
								Server.Args.Add(Arg.GetString()!);
							}
						}
					}
					if(Item.TryGetProperty("env", out var Env) && Env.ValueKind == JsonValueKind.Object){
						foreach(var Pair in Env.EnumerateObject()){
							if(Pair.Value.ValueKind == JsonValueKind.String){
								Server.Env[Pair.Name] = Pair.Value.GetString()!;
							}
						}
					}

					Result.Add(Server);
				}
			}
			return Result;
		}
	}

	private partial void Warn(str Message){
		lock(Warnings){
			Warnings.Add(Message);
		}
		AppLog.Warn(Message);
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
}
