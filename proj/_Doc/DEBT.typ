// Pryts 工程債與決策登記。由 fixer-cfg 建立（2026-12-17）。
// 體例: 每條決策一節, 寫明結論、理由、日期、復審條件。
// 此檔只登「記錄在案的取捨」; 任務清單類的待辦不進這裏。

= 不引入 IFileSystem（文件讀寫保持直連 System.IO）

*結論*: Biz 層的文件讀寫不接 `TestableIO.System.IO.Abstractions` 一類的 IFileSystem 抽象,
保持直連 `System.IO`。

*理由*:
- Pryts 是純桌面應用(Windows／Linux 頭), 文件系統永遠存在, 沒有「換實現」的現實需求;
- 會話持久化已經抽象爲 `ISessionStore`(契約層零 IO), 工具層的路徑操作收斂在 `ToolPath`——
  需要 mock 的測試面已經由這兩個接口覆蓋, 310 個既有用例全部以臨時目錄測真文件;
- 引入第三方抽象層要付: 每個調用點改寫、AOT 面擴大、與現有 ToolPath/ISessionStore 的職責重疊。
- 規範(tsinswreng-csharp 1.1.2.2.1)要求「用戶未安裝則先請示用戶」——本條即請示後的裁決記錄。

*復審條件*: 出現 Browser 頭真實排期, 或出現「同一套 Biz 邏輯要在無文件系統環境跑」的需求時,
連同 AppCfg 下沉一起重新評估。

= ACP 拒絕逐會話 mcpServers（應用級 MCP 配置）

*結論*: ACP 的 `session/new` 收到非空 `mcpServers` 一律回 `-32602`, 錯誤訊息指向應用級配置
(`KeysAppCfg.McpServers`)。

*理由*: Pryts 的 MCP 是應用級配置——清單住在配置鍵、工具統一經註冊表進模型、
受權限模式與命令閘門管轄。接受客戶端逐會話透傳等於在權限與閘門之外另開一條掛載通道:
客戶端塞進來的工具既不走應用配置、也不受閘門審查, 模型的能力面就繞開了使用者的控制。
要支援得先回答「透傳工具算不算只讀模式下的副作用」——在那之前明確拒絕好過靜默假裝支援。

*復審條件*: ACP 客戶端生態普遍依賴逐會話 MCP 且使用者提出需求時,
先設計「透傳工具的權限歸屬」再開通道。

= 轡的無界面入口獨立成 Pryts.Headless（Server 留殼）

*結論*: `--acp`／`--run`／`--list`／`--delete` 遷至獨立入口專案 `Pryts.Headless`
(只引 Core＋Biz＋Biz.LocalClient); `Pryts.Server` 按模板規矩留殼
(Kestrel＋遷移子命令, 示範端點已清)。

*理由*: 無界面進程是「沒有界面的本地客戶端」, 掛在 HTTP 服務端專案下會攜帶
Kestrel／ASP.NET／Postgres 整套 Web 棧——NativeAOT 單檔體積直接受害,
雙產品形態也不該同居一個 Exe(審查設-2／劃-2)。

*復審條件*: 出現真正的服務端需求(遠端驅動、多用戶)時, 從 Pryts.Server 留殼處重新生長。

= 模板遺骸清空排期（第二波, 跨域聯動）

*結論*: 下列模板遺骸保留至第二波, 由 lead 統一排程清空:
`Pryts.Core/Domains/User`（已加 Mark.cs 標記）、`Pryts.Biz.Server`（Db／Domains／Infra）、
`Pryts.Biz/Domains/User`、`Pryts.Client.Net/ClientUser`、`Pryts.Scripts/GenAppJsonCtx` 的用戶域引用。
本波（第一波）已完成的安全部分: `Pryts.Ui/Views/Account` 刪除、
`Pryts.LangPack/Languages/*.json` 舊管線遺留刪除、`Pryts.Server/Http` 清空留說明。

*理由*: 完整清空需要同時動四個協作者的檔案域, 四路並行期間做跨域機械改動
會產生大量合併衝突; 與 AppCfg 下沉(工-1 第二波)性質相同, 合併排程更穩。

*復審條件*: 第一波四方合併後。
