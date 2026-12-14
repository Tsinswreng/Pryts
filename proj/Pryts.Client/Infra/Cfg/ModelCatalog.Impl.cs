//Impl: 聲明見 ModelCatalog.cs。
namespace Pryts.Client.Infra.Cfg;

using System.Text.Json;
using Pryts.Core;

public static partial class ModelCatalog{
	public static partial IList<ModelEntry> Parse(str Json){
		var R = new List<ModelEntry>();
		if(str.IsNullOrWhiteSpace(Json)){
			return R;
		}

		JsonDocument Doc;
		try{
			Doc = JsonDocument.Parse(Json);
		} catch(JsonException Ex){
			AppLog.Warn(
				$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.Models)}` is not valid JSON: {Ex.Message}; "
				+ "the model list is empty."
			);
			return R;
		}

		using(Doc){
			var Root = Doc.RootElement;
			if(Root.ValueKind != JsonValueKind.Array){
				AppLog.Warn(
					$"`{nameof(KeysAppCfg)}.{nameof(KeysAppCfg.Models)}` must be a JSON array, "
					+ $"but got {Root.ValueKind}; the model list is empty."
				);
				return R;
			}
			foreach(var Item in Root.EnumerateArray()){
				if(Item.ValueKind != JsonValueKind.Object){
					AppLog.Warn($"Model list entry is not a JSON object (got {Item.ValueKind}); skipped.");
					continue;
				}
				var Id = ReadStr(Item, "id") ?? "";
				if(Id.Length == 0){
					AppLog.Warn("Model list entry has no `id`; skipped.");
					continue;
				}
				R.Add(new ModelEntry{
					Id = Id,
					Name = ReadStr(Item, "name") ?? "",
				});
			}
		}
		return R;
	}

	[Doc("讀字串成員; 不是物件或型別不符時回 null。")]
	static str? ReadStr(JsonElement Obj, str Name){
		if(Obj.ValueKind != JsonValueKind.Object){
			return null;
		}
		// 鍵名大小寫不敏感: 配置文件常見 `Id`/`Name`, 程式內部用 `id`/`name`;
		// 大小寫不同就當成沒配置, 使用者只會看到「未配置模型」而查不出原因。
		if(Obj.TryGetProperty(Name, out var El) && El.ValueKind == JsonValueKind.String){
			return El.GetString();
		}
		foreach(var Prop in Obj.EnumerateObject()){
			if(str.Equals(Prop.Name, Name, StringComparison.OrdinalIgnoreCase)
				&& Prop.Value.ValueKind == JsonValueKind.String){
				return Prop.Value.GetString();
			}
		}
		return null;
		return El.GetString();
	}
}
