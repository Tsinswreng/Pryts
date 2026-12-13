namespace Pryts.Ui.Views.Settings;

using Pryts.Core.Infra;
using Pryts.Ui.Infra;
using Tsinswreng.CsCore;

[Doc("""
設定面板的 ViewModel：模型、API 金鑰、工作目錄、權限模式。

*讀寫邊界*：只在 `LoadFromCfg`／`Save` 兩個方法裡碰配置門面；
屬性本身是純狀態，讓輸入過程中的每一次按鍵都不會寫檔。按「保存」才落盤。

*保存後的影響*：寫回 `AppCfg` 後呼叫 `OnSaved`，由主窗體重讀配置並更新權限顯示；
本類不引用主窗體，職責單一。
""")]
public partial class VmSettings : AppVmBase, IMk<VmSettings> {
	[Doc("供 `Mk()` 使用的無參構造器；`Mk()` 會呼叫 `Init()`。")]
	protected partial VmSettings();

	[Doc("不注入依賴的建立方式；容器沒有註冊時由 `Di.DiOrMk` 退回它。")]
	public static partial VmSettings Mk();

	[Doc("模型名。")]
	public str Model {
		get;
		set { SetProperty(ref field, value); }
	} = "";

	[Doc("API 金鑰；界面上以密碼字元顯示。")]
	public str ApiKey {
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

	[Doc("從配置載入當前值；配置未建立時退回默認值。")]
	public partial void LoadFromCfg();

	[Doc("把當前值寫回配置並保存。")]
	public partial void Save();

	[Doc("解析 `KeysAppCfg.McpServers` 的 JSON；只取名稱，不顯示其餘欄位。")]
	private static partial str ParseMcpServers(str Raw);
}
