namespace Pryts.Core.Domains.User;

[Doc("""
模板遺骸標記（2026-12-17, fixer-cfg, 經 lead 仲裁）。

本資料夾（Domains/User: Dto／Po／Svc）與 Pryts.Biz.Server、Pryts.Biz/Domains、
Pryts.Client.Net/ClientUser、Pryts.Scripts/GenAppJsonCtx 同屬模板 TswgCsTpl_App 的
用戶示範域——Pryts 是單機桌面轡，沒有這條業務。

*爲何現在還在*: 清空它需要上述四處聯動（都在不同協作者的檔案域內），
四路並行期間做跨域機械改動會產生大量合併衝突；已排入第二波，
由 lead 統一排程（與 AppCfg 下沉同一波）。
*在那之前*: 本域代碼原樣保留、可編譯、不參與任何轡的功能;
新的轡代碼不得引用這裏的任何型別。
""")]
public static partial class TemplateLeftover {
}
