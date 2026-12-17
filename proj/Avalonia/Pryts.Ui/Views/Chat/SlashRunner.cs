namespace Pryts.Ui.Views.Chat;

using Pryts.Core.Agent;
using Pryts.Core.Session;
using Tsinswreng.CsCore;

[Doc("""
斜線命令的執行器：一條已解析的命令 → 對會話／配置的實際動作。

*爲何從 VmChat 抽出*: 命令的執行只依賴引擎接口與配置門面，
不含 UI 線程與顯示集合；抽成獨立類後：
一、VmChat 只剩編排（解析→派發→顯示結果）；
二、命令效果（開新會話、寫中繼資料、寫配置）可以脫離 Vm 單獨斷言；
三、日後加命令（如 `/cwd`）只動本類與 `SlashCmd` 的解析。

*結果的表達*: 執行器不直接碰顯示集合，結果以 `Rtn` 回給呼叫方（VmChat）
決定怎麼顯示——「命令做了甚麼」與「畫面怎麼呈現」分開。
""")]
public partial class SlashRunner {
	[Doc("會話服務；`/clear` 建新會話用。未就緒時命令回「未就緒」。")]
	public IAgentSvc? Agent {
		get;
		set;
	}

	[Doc("會話存儲；`/model` 讀寫中繼資料用。")]
	public ISessionStore? Store {
		get;
		set;
	}

	[Doc("壓縮器；`/compact` 用。")]
	public ICompactor? Compactor {
		get;
		set;
	}

	[Doc("當前會話 id；空表示尚未選擇會話。")]
	public str SessId {
		get;
		set;
	} = "";

	[Doc("權限寫入的可替換入口；null 表示寫 AppCfg 並保存。測試用它不碰真實配置。")]
	public Action<str>? WritePermCfg {
		get;
		set;
	}

	[Doc("權限讀取的可替換入口；null 表示讀 AppCfg。")]
	public Func<str>? ReadPermCfg {
		get;
		set;
	}

	[Doc("執行一條已解析的命令。")]
	public partial Task<SlashRtn> Run(SlashCmd Cmd, CT Ct);
}

[Doc("一條斜線命令的執行結果；由 VmChat 轉成氣泡或狀態列文字。")]
public class SlashRtn {
	[Doc("結果文字；給使用者看的，已本地化。")]
	public str Text {
		get;
		set;
	} = "";

	[Doc("是否爲錯誤（顯示成錯誤氣泡而非提示）。")]
	public bool IsError {
		get;
		set;
	}

	[Doc("`/clear` 成功後的新會話 id；其他命令爲空。VmChat 據此切換會話。")]
	public str NewSessId {
		get;
		set;
	} = "";

	[Doc("成功結果。")]
	public static SlashRtn Ok(str Text, str NewSessId = "") {
		return new SlashRtn { Text = Text, NewSessId = NewSessId };
	}

	[Doc("失敗結果。")]
	public static SlashRtn Err(str Text) {
		return new SlashRtn { Text = Text, IsError = true };
	}
}
