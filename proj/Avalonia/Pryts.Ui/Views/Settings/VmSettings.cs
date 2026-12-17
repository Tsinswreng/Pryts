namespace Pryts.Ui.Views.Settings;

using System.Collections.ObjectModel;
using Pryts.Core.Infra;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

[Doc("""
設定面板的 ViewModel：多供應商模型配置、工作目錄、權限模式。

*讀寫邊界*：只在 `LoadFromCfg`／`Save` 兩個方法裡碰配置門面；
屬性本身是純狀態，讓輸入過程中的每一次按鍵都不會寫檔。按「保存」才落盤。

*多供應商*：供應商與模型都是可增刪改的清單（`Providers`）；
`LoadFromCfg` 把 `KeysAppCfg.Providers` 的 JSON 解析成編輯模型，
未配置時合成一個 default 供應商（讀舊全局三鍵），舊配置零改動可編輯。
`Save` 把編輯模型序列化回同一個鍵。

*保存後的影響*：寫回 `AppCfg` 後呼叫 `OnSaved`，由主窗體重讀配置並更新權限顯示；
本類不引用主窗體，職責單一。
""")]
public partial class VmSettings : AppVmBase, IMk<VmSettings> {
	[Doc("供 `Mk()` 使用的無參構造器；`Mk()` 會呼叫 `Init()`。")]
	protected partial VmSettings();

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它。")]
	public static partial VmSettings Mk();

	[Doc("供應商清單；至少一個（兼容層合成的 default 也算）。")]
	public ObservableCollection<VmProviderEdit> Providers {
		get;
		set { SetProperty(ref field, value); }
	} = [];

	[Doc($$"""
	默認模型引用。格式 `供應商名/模型id` 或純 `模型id`（解析語義見 `KeysAppCfg.Providers` 的鍵文檔）。
	*爲何仍是單值*: 引擎與會話的中繼資料都以單一模型引用運作；
	多供應商只是讓這個引用有了多個可指向的宿主。
	""")]
	public str Model {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("默認供應商名；空串表示用清單第一個。")]
	public str DefaultProvider {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("會話工作目錄；空串表示用應用儲存區。")]
	public str Cwd {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("是否為只讀權限模式。")]
	public bool IsReadOnly {
		get;
		set { SetProperty(ref field, value); }
	}

	[Doc("全局上下文窗口（token）；回退鏈最後一級。")]
	public str ContextWindowText {
		get;
		set { SetProperty(ref field, value); }
	} = "200000";

	[Doc("同一回覆內多個工具的並行上限；引擎側小於 1 按 1 處理。")]
	public str MaxToolParallelText {
		get;
		set { SetProperty(ref field, value); }
	} = "4";

	[Doc("MCP 伺服器名稱清單（只讀）；每行一個，沒有時顯示「（無）」，JSON 壞掉時顯示「配置無法解析」。")]
	public str McpServersText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("（無）");

	[Doc("設定面板底部的狀態文字。")]
	public str StatusText {
		get;
		set { SetProperty(ref field, value); }
	} = Todo.I18n("就緒");

	[Doc("保存成功後的回呼；由主窗體設定，用來同步權限與模型顯示。")]
	public Action? OnSaved {get;set;}

	[Doc("從配置載入當前值；供應商未配置時合成 default（舊全局三鍵），舊配置零改動可編輯。")]
	public partial void LoadFromCfg();

	[Doc("把當前值寫回配置並保存；供應商清單序列化回 `KeysAppCfg.Providers`。")]
	public partial void Save();

	[Doc("新增一個空白供應商，名字自動取「provider2」「provider3」…避開現名。")]
	public partial void AddProvider();

	[Doc("移除一個供應商；最後一個不許刪——模型配置至少要有一個宿主。")]
	public partial void RemoveProvider(VmProviderEdit Provider);

	[Doc("給指定供應商新增一個空白模型條目。")]
	public partial void AddModel(VmProviderEdit Provider);

	[Doc("移除一個模型條目。")]
	public partial void RemoveModel(VmModelEdit Model);

	[Doc("解析 `KeysAppCfg.McpServers` 的 JSON；只取名稱，不顯示其餘欄位。")]
	private static partial str ParseMcpServers(str Raw);

	[Doc("把編輯模型序列化成 `KeysAppCfg.Providers` 的 JSON（camelCase 鍵，AOT 安全的手寫 writer）。")]
	private static partial str SerializeProviders(ObservableCollection<VmProviderEdit> Providers);
}

[Doc("設定頁裡一個供應商的編輯模型。")]
public partial class VmProviderEdit {
	[Doc("供應商名；也是模型引用 `供應商/模型id` 的前綴。")]
	public str Name {
		get;
		set;
	} = "";

	[Doc("接口基地址；OpenAI 兼容協議。")]
	public str BaseUrl {
		get;
		set;
	} = "";

	[Doc("API 金鑰；空串表示本供應商不設鑰。")]
	public str ApiKey {
		get;
		set;
	} = "";

	[Doc("顯示名；空串表示用供應商名。")]
	public str DisplayName {
		get;
		set;
	} = "";

	[Doc("本供應商的上下文窗口回退值；空串／0 表示用全局鍵。以字串編輯，保存時解析。")]
	public str DefaultContextWindowText {
		get;
		set;
	} = "";

	[Doc("本供應商的模型清單。")]
	public ObservableCollection<VmModelEdit> Models {
		get;
		set;
	} = [];
}

[Doc("設定頁裡一個模型條目的編輯模型。")]
public partial class VmModelEdit {
	[Doc("模型 id；送給供應商的 `model` 欄位。")]
	public str Id {
		get;
		set;
	} = "";

	[Doc("顯示名；空串表示直接顯示 id。")]
	public str Name {
		get;
		set;
	} = "";

	[Doc("上下文窗口；空串／0 表示三級回退。以字串編輯，保存時解析。")]
	public str ContextWindowText {
		get;
		set;
	} = "";

	[Doc("是否支援工具調用。")]
	public bool SupportsTools {
		get;
		set;
	} = true;

	[Doc("是否支援圖片輸入。")]
	public bool SupportsImages {
		get;
		set;
	}

	[Doc("是否支援思考內容（reasoning）。")]
	public bool SupportsThinking {
		get;
		set;
	}
}
