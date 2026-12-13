namespace Pryts.Ui.Views.Settings;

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
		Model = AppCfg.Inst.Get(KeysAppCfg.Model);
		ApiKey = AppCfg.Inst.Get(KeysAppCfg.ApiKey);
		Cwd = AppCfg.Inst.Get(KeysAppCfg.Cwd);
		var Mode = AppCfg.Inst.Get(KeysAppCfg.PermMode);
		IsReadOnly = string.Equals(Mode, VmMain.PermReadOnly, StringComparison.OrdinalIgnoreCase);
	}

	public partial void Save() {
		try {
			// 1: 沒有可寫源時明確告知；靜默假裝保存成功會讓使用者以為設定生效了。
			if (AppCfg.Inst.Writable is null) {
				StatusText = Todo.I18n("未就緒：配置沒有可寫源");
				return;
			}

			// 2: 逐鍵寫入。空串也是有效值（例如清掉 API 金鑰），故不跳過。
			AppCfg.Inst.SetNoSave(KeysAppCfg.Model, Model.Trim());
			AppCfg.Inst.SetNoSave(KeysAppCfg.ApiKey, ApiKey.Trim());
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
}
