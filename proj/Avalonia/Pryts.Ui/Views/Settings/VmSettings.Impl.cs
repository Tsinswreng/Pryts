namespace Pryts.Ui.Views.Settings;

using System.Text.Json;
using Pryts.Client.Infra.Cfg;
using Pryts.Ui.Views.Main;

// 實現文件：只放 VmSettings 的函數實現，聲明見 VmSettings.cs。
public partial class VmSettings {
	protected partial VmSettings() {
	}

	public static partial VmSettings Mk() {
		var Vm = new VmSettings();
		Vm.LoadFromCfg();
		Vm.Init();
		return Vm;
	}

	public partial void LoadFromCfg() {
		// 1: 供應商。優先讀新鍵；空時走兼容層（舊全局三鍵合成 default），舊配置照常可編輯。
		var Profiles = ModelCatalog.ParseProviders(AppCfg.Inst.Get(KeysAppCfg.Providers));
		if (Profiles.Count == 0) {
			Profiles = MkCompatProfile();
		}
		Providers.Clear();
		foreach (var P in Profiles) {
			var Edit = new VmProviderEdit {
				Name = P.Name,
				BaseUrl = P.BaseUrl,
				ApiKey = P.ApiKey,
				DisplayName = P.DisplayName,
				DefaultContextWindowText = P.DefaultContextWindow > 0 ? P.DefaultContextWindow.ToString() : "",
			};
			foreach (var M in P.Models) {
				Edit.Models.Add(new VmModelEdit {
					Id = M.Id,
					Name = M.Name,
					ContextWindowText = M.ContextWindow > 0 ? M.ContextWindow.ToString() : "",
					SupportsTools = M.SupportsTools,
					SupportsImages = M.SupportsImages,
					SupportsThinking = M.SupportsThinking,
				});
			}
			Providers.Add(Edit);
		}
		DefaultProvider = AppCfg.Inst.Get(KeysAppCfg.DefaultProvider);
		Model = AppCfg.Inst.Get(KeysAppCfg.Model);

		// 2: 其餘鍵照舊。
		Cwd = AppCfg.Inst.Get(KeysAppCfg.Cwd);
		var Mode = AppCfg.Inst.Get(KeysAppCfg.PermMode);
		IsReadOnly = string.Equals(Mode, VmMain.PermReadOnly, StringComparison.OrdinalIgnoreCase);
		ContextWindowText = AppCfg.Inst.Get(KeysAppCfg.ContextWindow).ToString();
		MaxToolParallelText = AppCfg.Inst.Get(KeysAppCfg.MaxToolParallel).ToString();
		McpServersText = ParseMcpServers(AppCfg.Inst.Get(KeysAppCfg.McpServers));
	}

	[Doc("兼容層：Providers 未配置時，把舊全局三鍵包成一個 default 供應商。")]
	static IList<ProviderProfile> MkCompatProfile() {
		var Ctx = ModelCatalog.Load(AppCfg.Inst);
		// Load 已含兼容合成；攤平前先取供應商清單做不到（Flatten 只給模型），
		// 故這裏自己包：基地址與金鑰讀舊鍵，模型讀舊 Models JSON。
		var Models = ModelCatalog.Parse(AppCfg.Inst.Get(KeysAppCfg.Models));
		var Profile = new ProviderProfile {
			Name = "default",
			BaseUrl = AppCfg.Inst.Get(KeysAppCfg.ApiBaseUrl),
			ApiKey = AppCfg.Inst.Get(KeysAppCfg.ApiKey),
			Models = Models,
		};
		return [Profile];
	}

	private static partial str ParseMcpServers(str Raw) {
		if (str.IsNullOrWhiteSpace(Raw)) {
			return Todo.I18n("（無）");
		}

		try {
			using var Doc = JsonDocument.Parse(
				Raw
				,new JsonDocumentOptions {
					AllowTrailingCommas = true,
					CommentHandling = JsonCommentHandling.Skip,
				}
			);

			// 1: 兩種常見形狀都接受：根就是陣列，或 `{ "servers": [...] }`。
			var Root = Doc.RootElement;
			if (Root.ValueKind == JsonValueKind.Object
				&& Root.TryGetProperty("servers", out var Servers)
				&& Servers.ValueKind == JsonValueKind.Array) {
				Root = Servers;
			}
			if (Root.ValueKind != JsonValueKind.Array) {
				return Todo.I18n("配置無法解析");
			}

			// 2: 逐項取名稱；字串項直接當名稱，物件項取 `name`。
			var Names = new List<str>();
			foreach (var Item in Root.EnumerateArray()) {
				str? Name = null;
				if (Item.ValueKind == JsonValueKind.String) {
					Name = Item.GetString();
				} else if (Item.ValueKind == JsonValueKind.Object
					&& Item.TryGetProperty("name", out var NameElem)
					&& NameElem.ValueKind == JsonValueKind.String) {
					Name = NameElem.GetString();
				}
				if (!str.IsNullOrWhiteSpace(Name)) {
					Names.Add(Name!.Trim());
				}
			}
			return Names.Count == 0
				? Todo.I18n("（無）")
				: string.Join("\n", Names);
		} catch (JsonException) {
			return Todo.I18n("配置無法解析");
		}
	}

	public partial void Save() {
		try {
			// 1: 沒有可寫源時明確告知；靜默假裝保存成功會讓使用者以為設定生效了。
			if (AppCfg.Inst.Writable is null) {
				StatusText = Todo.I18n("未就緒：配置沒有可寫源");
				return;
			}

			// 2: 供應商清單整體序列化回新鍵；名字空白者跳過並提示（名字是引用語義的根）。
			var BadNames = Providers.Count(P => str.IsNullOrWhiteSpace(P.Name.Trim()));
			if (BadNames > 0) {
				StatusText = Todo.I18n($"有 {BadNames} 個供應商未填名字，已跳過；請補名字後再保存");
			}
			AppCfg.Inst.SetNoSave(KeysAppCfg.Providers, SerializeProviders(Providers));
			AppCfg.Inst.SetNoSave(KeysAppCfg.DefaultProvider, DefaultProvider.Trim());
			AppCfg.Inst.SetNoSave(KeysAppCfg.Model, Model.Trim());

			// 3: 其餘鍵照舊。ContextWindow／MaxToolParallel 解析失敗時不寫（保留舊值）。
			if (i64.TryParse(ContextWindowText.Trim(), out var Cw) && Cw > 0) {
				AppCfg.Inst.SetNoSave(KeysAppCfg.ContextWindow, Cw);
			} else {
				StatusText = Todo.I18n("上下文窗口不是正整數，已保留舊值");
			}
			if (i32.TryParse(MaxToolParallelText.Trim(), out var Mtp)) {
				// 引擎側小於 1 按 1 處理；配置層原值透傳（鍵 Doc 的行爲語義）。
				AppCfg.Inst.SetNoSave(KeysAppCfg.MaxToolParallel, Mtp);
			} else {
				StatusText = Todo.I18n("工具並行上限不是整數，已保留舊值");
			}
			AppCfg.Inst.SetNoSave(KeysAppCfg.Cwd, Cwd.Trim());
			AppCfg.Inst.SetNoSave(
				KeysAppCfg.PermMode
				,IsReadOnly ? VmMain.PermReadOnly : VmMain.PermFull
			);
			AppCfg.Inst.Save();

			StatusText = Todo.I18n("已保存");
			OnSaved?.Invoke();
		} catch (Exception Ex) {
			// 存檔失敗（權限、磁碟滿）要在面板上看得見，不可吞掉。
			StatusText = Todo.I18n($"保存失敗：{Ex.Message}");
		}
	}

	public partial void AddProvider() {
		// 自動取名避開現名；使用者可改。新供應商帶一個空模型，打開就能填。
		var I = Providers.Count + 1;
		while (Providers.Any(P => P.Name == $"provider{I}")) {
			I++;
		}
		Providers.Add(new VmProviderEdit { Name = $"provider{I}" });
	}

	public partial void RemoveProvider(VmProviderEdit Provider) {
		// 最後一個不許刪：模型配置至少要有一個宿主，否則 Save 會寫出空清單。
		if (Providers.Count <= 1) {
			StatusText = Todo.I18n("至少保留一個供應商");
			return;
		}
		Providers.Remove(Provider);
	}

	public partial void AddModel(VmProviderEdit Provider) {
		Provider.Models.Add(new VmModelEdit());
	}

	public partial void RemoveModel(VmModelEdit Model) {
		foreach (var P in Providers) {
			if (P.Models.Remove(Model)) {
				return;
			}
		}
	}

	private static partial str SerializeProviders(System.Collections.ObjectModel.ObservableCollection<VmProviderEdit> Providers) {
		// 手寫 writer 而非反射序列化：AOT 安全，鍵名 camelCase 與解析端約定一致。
		using var Ms = new MemoryStream();
		using (var W = new Utf8JsonWriter(Ms)) {
			W.WriteStartObject();
			foreach (var P in Providers) {
				var Name = P.Name.Trim();
				if (Name.Length == 0) {
					continue;
				}
				W.WriteStartObject(Name);
				W.WriteString("baseUrl", P.BaseUrl.Trim());
				if (!str.IsNullOrWhiteSpace(P.ApiKey)) {
					W.WriteString("apiKey", P.ApiKey.Trim());
				}
				if (!str.IsNullOrWhiteSpace(P.DisplayName)) {
					W.WriteString("displayName", P.DisplayName.Trim());
				}
				if (i64.TryParse(P.DefaultContextWindowText.Trim(), out var Dcw) && Dcw > 0) {
					W.WriteNumber("defaultContextWindow", Dcw);
				}
				W.WriteStartArray("models");
				foreach (var M in P.Models) {
					var Id = M.Id.Trim();
					if (Id.Length == 0) {
						continue;
					}
					W.WriteStartObject();
					W.WriteString("id", Id);
					if (!str.IsNullOrWhiteSpace(M.Name)) {
						W.WriteString("name", M.Name.Trim());
					}
					if (i64.TryParse(M.ContextWindowText.Trim(), out var Mcw) && Mcw > 0) {
						W.WriteNumber("contextWindow", Mcw);
					}
					// 能力三項照契約默認（true/false/false）只寫非默認值，配置檔更短。
					if (!M.SupportsTools) {
						W.WriteBoolean("supportsTools", false);
					}
					if (M.SupportsImages) {
						W.WriteBoolean("supportsImages", true);
					}
					if (M.SupportsThinking) {
						W.WriteBoolean("supportsThinking", true);
					}
					W.WriteEndObject();
				}
				W.WriteEndArray();
				W.WriteEndObject();
			}
			W.WriteEndObject();
		}
		return System.Text.Encoding.UTF8.GetString(Ms.ToArray());
	}
}
