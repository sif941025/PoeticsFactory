# AI_LOG — Poetics Factory 專案持續交接紀錄

## Latest distribution state — v0.0.56 Testing (2026-12-16; mirror manifest rechecked)

- **Current stable channel:** v0.0.52. `GuildhestLooper/main/pluginmaster.json` keeps `AssemblyVersion=0.0.52.0` and Install/Update URLs on the v0.0.52 ZIP.
- **Current Testing channel:** v0.0.56. The same manifest declares `TestingAssemblyVersion=0.0.56.0` and `DownloadLinkTesting` to `testing-v0.0.56/poetics-factory-latest.zip`.
- **Versioned source candidate:** `feature/intelligent-leveling-duty-ilvl-controller`; its `PoeticsFactory.csproj` declares Version / AssemblyVersion `0.0.56 / 0.0.56.0`.
- **Documentation mismatch:** that branch's README and CHANGELOG still show v0.0.55. The v0.0.55 changelog describes the duty-driven Intelligent Leveling controller (actual equipped average iLvl vs highest level-eligible AutoDuty leveling duty, minimal Poetics gear upgrade selection, equip-and-recheck, Porta Decumana shortfall farming, and AutoDuty repair integration). The mirror manifest's v0.0.56 TestingChangelog describes a UI refresh: AutoDuty / Intelligent Leveling is the first tab, simplified header/dependency status, tooltip explanations, and expandable groups for repair, automation, manual exchange, Stylist and party messages.
- The mirror manifest says Windows build/package validation passed for v0.0.56, but this session has not independently identified the exact v0.0.56 Actions run or verified the release asset checksum. Do not invent either.
- **Live in-game validation remains required.** Test the v0.0.56 UI and Intelligent Leveling workflow in FFXIV, including AutoDuty pause/resume, iLvl gating, minimal gear selection/equipping, Poetics shortfall farming and repair behavior.
- The previously documented v0.0.54 branch/PR #12 and Actions run are historical, not the latest Testing channel. Recheck the candidate branch HEAD, PR and Actions before further code changes.
- This section supersedes the older v0.0.54 "Latest active development state" header below. Historical entries are retained as history.

---


## Latest active development state — v0.0.54 Enna navigation and multi-item exchange fixes (2026-12-16; build and Release passed; in-game validation pending)

- Current source branch: `fix/vendor-navigation-and-multi-purchase-v0.0.54`.
- Current branch HEAD: `2775b25dd8364511c63d9e9a2e0d98b933d1231c`.
- PR #12: [Fix Enna navigation and multi-item Poetics exchange (v0.0.54)](https://github.com/sif941025/PoeticsFactory/pull/12), Open / Draft / not merged. Base: `staging/poetics-v0.0.52-gear-solo-autoduty`.
- v0.0.54 Release: [testing-v0.0.54](https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.54). ZIP: [poetics-factory-latest.zip](https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.54/poetics-factory-latest.zip), 134,577 bytes, SHA-256 `39439472b382ef5f648f3a27974ef0893e513b9d4125b88da8a878b4e4589fc8`.
- GitHub Actions run [49765926919](https://github.com/sif941025/PoeticsFactory/actions/runs/49765926919) succeeded on the final v0.0.54 source SHA: .NET 10 / Dalamud API 15 restore and build, manifest/DLL version verification, ZIP packaging, artifact upload, testing tag update and Release upload all passed.
- The first attempted build on commit `f4773c434791fad090140db97805580beafb6170` failed with two CS0136 local-variable scope collisions in `ExchangeProfileManager.cs`. Renamed the Currency Exchange-specific locals to `currencyUnavailableName`; final build on `2775b25...` succeeded. Earlier build failures are retained as history and are not the final result.
- Confirmed screenshot root cause for Hismena: `Augmented Shire Philosopher's Thighboots` (Item ID 16381) is DoM gear shared by base classes THM/ACN and magic jobs. `VendorShopOpener.IsMagicJobItem` omitted THM and ACN (and also CNJ/BLU), causing the plugin to select the DoW menu route. v0.0.54 includes CNJ/THM/ACN/BLU in the DoM classification.
- Currency Exchange paging now treats the exact live Item ID as authoritative, retries a stale tab-selection state at most twice with a cooldown, and continues the remaining queue if one selected item is not exposed instead of aborting every later item.
- Multi-item purchasing no longer stops at the initial “shop closed” guard before the same-vendor reopen path. After a verified inventory delivery, the queue advances only when the requested owned quantity is met. The next item can reopen the same vendor's shop. Skipped items are tracked across vendor locations and cause the final overall workflow outcome to be Failed, preventing AutoDuty from resuming as though all selected gear had been acquired.
- Enna's built-in location is already the Rhalgr's Reach preset: Territory 635, Map 366, coordinates 13.9 / 11.6, NPC Base ID 1019450 with alternate 1036847. v0.0.54 increases the player-side approach clearance, retries transient VNAV movement rejection, locates the NPC even before it becomes targetable, waits before interacting, and logs nearby EventNpc names/Base IDs when Enna cannot be resolved. The exact in-game navigation failure cause is not yet proven because a post-fix live log has not yet been supplied.
- GuildhestLooper `main/pluginmaster.json` was updated in commit `7b2c38900a51be69c01255a5106fd215d301ef44`: stable `AssemblyVersion` and Install/Update URLs remain at `0.0.52.0` / v0.0.52, while `TestingAssemblyVersion` is `0.0.54.0` and Testing points to the v0.0.54 ZIP. The first mirror-verification run [49766211076](https://github.com/sif941025/GuildhestLooper/actions/runs/49766211076) correctly exposed an outdated assertion that expected the Testing URL to equal the Stable URL. Updated `.github/workflows/poetics-factory-testing.yml` in commit `9eda8991646340771a9d1ab782c4bc64fd8b6476` to validate Install/Update against `poetics-v<stable>` and Testing against `testing-v<testing>` separately. Verification run [49766517440](https://github.com/sif941025/GuildhestLooper/actions/runs/49766517440) succeeded; legacy mirror metadata and standalone stable/testing channel links are now verified.
- **Live FFXIV validation is still required.** Test Enna auto-navigation to the actual NPC; verify Hismena selects DoM and exposes Item ID 16381; test Armor and Accessories tab switching; then test at least two selected items at the same vendor and multiple vendors. Every purchased item must show both the exact Poetics deduction and the inventory count increase. If a listing is skipped or navigation fails, keep AutoDuty paused and capture the updated Poetics Factory / Dalamud log.
- The v0.0.52 stable Install/Update channel has not been replaced. The v0.0.54 package is the Testing build only. PoeticsFactory `main` remains the older embedded v0.0.14 mirror; active plugin development is on the branch above.

---

## Previous latest development state — v0.0.51 Duty Support in-progress start fix (superseded by v0.0.54)

- Current source branch: `fix/threshold-exchange-resume-loop`.
- Branch HEAD: `162daf24b85719ff20b5a06a75a174e5b2a0959e`.
- PR #9: [Fix solo Duty Support continuation (v0.0.51)](https://github.com/sif941025/PoeticsFactory/pull/9), Open / Draft / not merged.
- User supplied a v0.0.50 screenshot from a live fight against Ultima Weapon with NPC party members. Start was blocked with “In-duty start is available only in a verified solo run of The Porta Decumana.”
- v0.0.50 checked only ContentFinderCondition ID 830. Duty Support can leave that current ID unset. v0.0.51 also recognizes TerritoryType ID 348 for The Porta Decumana, retaining the requirement that the live in-duty check sees exactly one human party member. Multiplayer and other in-progress duties remain blocked.
- If a future start is still blocked, the controller now records the current content ID, territory ID and human party-member count for diagnosis.
- The v0.0.50 gear planner features remain: select/clear the filtered list, set remaining quantities, and protect one normal item / two rings by default. Extra quantities remain available when protection is turned off.
- GitHub Actions run [49689552022](https://github.com/sif941025/PoeticsFactory/actions/runs/49689552022) succeeded: .NET 10 / Dalamud API 15 restore/build, package verification, artifact upload, testing tag and release.
- Testing release: [v0.0.51](https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.51); ZIP: [poetics-factory-latest.zip](https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.51/poetics-factory-latest.zip), 125,393 bytes, SHA-256 `4de071392b4b3c1970248fad77a2865bae64e9cd5f6f591681362ac4613e1b5e`.
- GuildhestLooper `main/pluginmaster.json` updated in commit `991bff0dcf8430a1434caf968256cf225f018383`: v0.0.51.0, API 15, not testing-exclusive, all three links point to the v0.0.51 ZIP. Verification run [49689887848](https://github.com/sif941025/GuildhestLooper/actions/runs/49689887848) succeeded.
- **Live in-game validation of the v0.0.51 fallback is still pending.** The user should retry the same NPC duty and confirm it starts the current run, then ensure a multiplayer duty remains blocked. CI confirms build/package only.
- Canonical source is the branch above; PoeticsFactory `main` remains the old embedded v0.0.14 mirror. Historical handoff pointers below are superseded by this current state.

---

## Previous latest development state — v0.0.50 solo-duty continuation and gear quantities (superseded by v0.0.51)

- Current source branch: `fix/threshold-exchange-resume-loop`.
- Branch HEAD: `5389fc43a61ba1e6eefa56014c8d8bebdbf7b5cb`.
- Base remains the confirmed v0.0.47 purchase branch `test/v0.0.47-currency-exchange-callback`, HEAD `a17f6dbe6ef88ae6695738a630cc8c0197ca1c38`. The user's successful single in-game purchase on v0.0.47 remains the known-good purchase baseline.
- PR #9: [Continue solo duty and add gear quantities (v0.0.50)](https://github.com/sif941025/PoeticsFactory/pull/9), Open / Draft / not merged.
- v0.0.50 allows a start inside a verified solo run of The Porta Decumana (ContentFinderCondition 830 with one human party member). Other in-progress duties and multiplayer duties remain blocked. An in-progress solo start attaches to the current duty rather than queuing another one.
- The Gear planner now has “Select all shown” and “Clear shown selections”; both act only on the current job, level, slot and name filters.
- Each gear row has a “To acquire” number. The saved target remains the desired total owned count; the UI displays the current missing amount, which decreases when inventory refresh verifies a purchase.
- Owned-gear protection defaults to on. It limits normal gear to one owned copy and rings to two. Turning it off permits extra copies. Both manual and threshold-triggered purchases use the same missing-count guard.
- Saved equipment targets are now preserved during profile normalization instead of being forced back to one.
- Initial CI run [49687245422](https://github.com/sif941025/PoeticsFactory/actions/runs/49687245422) exposed a missing item lookup and use of `Length` on an `IReadOnlyList`; both were fixed before the final push.
- Final GitHub Actions run [49687601888](https://github.com/sif941025/PoeticsFactory/actions/runs/49687601888) succeeded: .NET 10 / Dalamud API 15 build, package verification, artifact upload, testing tag and release.
- Testing release: [v0.0.50](https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.50); ZIP: [poetics-factory-latest.zip](https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.50/poetics-factory-latest.zip), 125,250 bytes, SHA-256 `cefded0e45cf1fbcabc9af56ee48a04223a018504f5e6a9f44c2c24988dbe4e2`.
- GuildhestLooper `main/pluginmaster.json` updated in commit `60a0d51ed504f26b1e410fb48237a2d68f571e24`: AssemblyVersion and TestingAssemblyVersion `0.0.50.0`, both API levels 15, not testing-exclusive, and all three URLs point at the v0.0.50 ZIP. Mirror/manifest verification run [49687990537](https://github.com/sif941025/GuildhestLooper/actions/runs/49687990537) succeeded.
- **Live FFXIV validation remains outstanding.** CI proves compilation and packaging only. Verify solo mid-run continuation, multiplayer blocking, filtered bulk selection/clear, one-copy/two-ring limits, extra copies with protection disabled, and the remaining count after a verified purchase.
- Canonical source is the branch above; PoeticsFactory `main` remains the old embedded v0.0.14 mirror. Historical handoff instructions below are superseded; always follow this current state.

---

## Previous latest development state — v0.0.49 explicit exchange outcomes (superseded by v0.0.50)

- Current source branch: `fix/threshold-exchange-resume-loop`.
- Branch HEAD at handoff: `60eb359a01edab85c336b378a382207836b32a2f`.
- Base remains the confirmed v0.0.47 purchase branch `test/v0.0.47-currency-exchange-callback`, whose HEAD is `a17f6dbe6ef88ae6695738a630cc8c0197ca1c38`. The user's successful single in-game purchase on v0.0.47 remains the known-good purchase baseline.
- PR #9: [Resume farming after verified Poetics gear exchange (v0.0.49)](https://github.com/sif941025/PoeticsFactory/pull/9), Open / Draft / not merged.
- v0.0.49 adds `ExchangeProfileManager.GearWorkflowOutcome` with `NotStarted`, `Running`, `Completed`, `NoWork` and `Failed`. `DutyAutomationController` now resumes only for explicit `Completed` or `NoWork` outcomes; it no longer matches English status text. Failed starts, vendor failures and cancellations remain paused.
- The v0.0.48 threshold latch and farming-mode resume flow are retained; the v0.0.47 validated purchase callback, price checks and inventory/currency verification are unchanged.
- Push CI run [49681586344](https://github.com/sif941025/PoeticsFactory/actions/runs/49681586344) succeeded: .NET 10 / Dalamud API 15 restore and build, packaged plugin verification, testing artifact upload, tag update and GitHub Release all passed.
- Testing artifact `PoeticsFactory-v0.0.49`: 121,485 bytes; SHA-256 `744d885adecf47f83c33deb80bf2ee0f02d62fbd13550bb32bee12a738994a17`.
- Release: https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.49; ZIP: https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.49/poetics-factory-latest.zip.
- Shared `sif941025/GuildhestLooper/main/pluginmaster.json` updated in commit `a893971b02409de3f15414ecca7b93dfb297f75a`. AssemblyVersion / TestingAssemblyVersion are `0.0.49.0`; both API levels are 15; IsTestingExclusive is false; Install / Update / Testing all point to the v0.0.49 ZIP.
- GuildhestLooper's first manifest verification run [49682055290](https://github.com/sif941025/GuildhestLooper/actions/runs/49682055290) failed because its legacy-mirror check required the standalone pluginmaster version to equal the archived embedded v0.0.14 mirror. This conflicted with the standalone-source architecture documented in that repository. Updated `.github/workflows/poetics-factory-testing.yml` in commit `2ebd103c47873d21cde67ddce5314ff246ec34ab`: it still verifies and builds the v0.0.14 legacy mirror, while separately checking that pluginmaster points to the matching newer standalone release and API 15. Verification run [49682632165](https://github.com/sif941025/GuildhestLooper/actions/runs/49682632165) succeeded.
- The complete live FFXIV farm → threshold → all-vendor exchange → same-mode resume flow remains unverified. CI proves compilation and packaging, not in-game behavior.
- Canonical source is the branch above; `main` remains the handoff-log branch and is not the active plugin source.
---

> **這份檔案是 Poetics Factory 的長期 AI 開發交接紀錄（Source of Truth for AI Handoff）。**
> 新對話接手本專案時，必須先讀完本檔，再檢查 GitHub 上的最新分支、Commit、PR、CI 與 Release；不可只依賴聊天摘要。
>
> Canonical path: `main/AI_LOG.md`
> Last updated: **2026-12-16 09:11 (Asia/Taipei)**

## Historical testing state — v0.0.47 (known-good purchase baseline; superseded by v0.0.49)

- Latest tested source base: `test/v0.0.46-eventdata-restore`, commit `14c64f1cd19743da5d391cc0be1b5f89e35791d4` (Poetics Factory v0.0.46).
- Current fix branch: `test/v0.0.47-currency-exchange-callback`.
- Current branch HEAD: `a17f6dbe6ef88ae6695738a630cc8c0197ca1c38`.
- v0.0.47 fixes the Currency Exchange request gate: the game can open the item-bearing SelectYesno dialog while `FireCallback()` returns `false`; the return value is now diagnostic only, and the state machine proceeds to validate the live prompt.
- The existing item ID, localized item name, Poetics currency, exact total price, native Yes-button dispatch, and dual inventory/currency verification remain required. The purchase request itself is still sent once; it is not retried automatically.
- v0.0.47 build/package verification: GitHub Actions run `49547556500` — success.
- Testing release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.47>
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.47/poetics-factory-latest.zip> (120,974 bytes).
- Shared Dalamud manifest updated to `0.0.47.0` in `sif941025/GuildhestLooper` commit `43a069f43c96bdd372a342fdc76c75baca19e27a`; Install / Update / Testing all point to the v0.0.47 ZIP.
- Important: CI verifies compilation and packaging only. Live FFXIV validation is still pending. Success must be confirmed by the confirmation dialog closing, Poetics decreasing by the exact price, and the item count increasing by one.

---

## 0. 給下一個 AI 對話的第一條指令

先閱讀本檔，然後依序確認：

1. Repository：`https://github.com/sif941025/PoeticsFactory`
2. 主要開發分支：`test/v0.0.21-vnav-vendor-approach`
3. 最新開發分支 HEAD、PR #3、最近一次 GitHub Actions、最新 Release。
4. `GuildhestLooper/main/pluginmaster.json` 中 PoeticsFactory 的版本與下載連結。
5. 確認本紀錄中的狀態是否已被新 Commit、Release、使用者遊戲內測試或新問題覆蓋。

**重要：目前 repository 的預設 `main` 分支仍是舊版 v0.0.14，並不是目前的主開發程式碼。** 目前 v0.0.42 的實際程式碼位於 `test/v0.0.21-vnav-vendor-approach`。不要因為 GitHub 預設開啟 main，就在未檢查的情況下把舊版 main 當成最新程式碼。

---

## 1. 專案基本資料

- 專案：Poetics Factory
- Repository：`sif941025/PoeticsFactory`
- 類型：FFXIV Dalamud Plugin
- 開發環境：Dalamud API 15、.NET 10、`net10.0-windows`
- 主要功能：The Porta Decumana 詩學農場流程、詩學餘額／門檻管理、裝備規劃、跨 NPC 詩學兌換。
- 插件使用者的目標：在詩學達到設定門檻後停止繼續排本，改為前往需要的詩學 NPC，兌換 Gear 頁面勾選且尚未持有的裝備。
- 使用者玩 FFXIV International Server。UI 名稱、遊戲資料與 Item ID 應以遊戲實際資料為準。

## 2. Branch / PR / Release 現況（2026-12-15）

### 主要開發分支

- Branch：`test/v0.0.21-vnav-vendor-approach`
- HEAD：`c0635640a5dc6b3e5d67737b495b6338120e1807`（v0.0.42 preserves the complete native AtkEvent payload; event-chain diagnostics）
- Branch URL：<https://github.com/sif941025/PoeticsFactory/tree/test/v0.0.21-vnav-vendor-approach>
- 這是 v0.0.42 的實際來源分支。程式修改應先確認使用者目前要繼續的分支，再在這個開發分支上工作；不要直接修改舊版 main 的程式碼。

### Pull Request

- PR #3：<https://github.com/sif941025/PoeticsFactory/pull/3>
- Title：Complete Poetics exchange across all five vendor levels with automatic confirmation
- Base：`feature/automatic-exchange-purchasing`
- Head：`test/v0.0.21-vnav-vendor-approach`
- 狀態：**Open / Draft / 尚未合併**
- PR head SHA：`c0635640a5dc6b3e5d67737b495b6338120e1807`
- 不要宣稱 PR 已合併。若後續 PR 狀態改變，請重新查 GitHub。

### 最新測試版

- Version：`0.0.42`
- AssemblyVersion：`0.0.42.0`
- Release：<https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.42>
- ZIP：<https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.42/poetics-factory-latest.zip>
- ZIP size：129,187 bytes
- Push build run：<https://github.com/sif941025/PoeticsFactory/actions/runs/49526361647> — success on SHA `c0635640a5dc6b3e5d67737b495b6338120e1807`.
- PR validation run：<https://github.com/sif941025/PoeticsFactory/actions/runs/49526375211> — success on the same SHA.
- Result：**.NET 10 / Dalamud API 15 build, package verification, ZIP upload, testing tag update and GitHub Release upload all succeeded.**

### Custom Plugin Repository

- Repository：<https://github.com/sif941025/GuildhestLooper>
- Manifest：<https://github.com/sif941025/GuildhestLooper/blob/main/pluginmaster.json>
- PoeticsFactory manifest updated and verified at `0.0.42.0`.
- Manifest update commit：`e81ea3796e7c05dfe937ced2feb118362ee1bd04`
- Install / Update / Testing URLs all point to the v0.0.42 ZIP.
- GuildhestLooper 的其他插件項目必須保留；修改 manifest 時只更新 PoeticsFactory entry，不可覆蓋其他插件。

### 預設 main 分支注意事項

- Repository default branch：`main`
- main HEAD（本次 v0.0.41 AI_LOG 更新前）：`cbf155da14a7d290d4da310569536b0d0787d1ef`
- 已修改 `.github/workflows/poetics-factory-testing.yml`，對 `AI_LOG.md`、`README.md`、`CHANGELOG.md` 設定 `paths-ignore`，避免純交接紀錄／文件更新不斷觸發舊版 main 的測試封裝工作。
- main 的 `PoeticsFactory.csproj` 仍為 v0.0.14。
- main README / CHANGELOG 也仍描述 v0.0.14。
- **main 是舊線，v0.0.42 開發不在 main。** 本檔放在 main 是為了長期保留交接紀錄；這不代表應把 v0.0.37 程式碼或功能描述誤認為已經合併至 main。

---

## 3. 目前已實作的功能概覽

### 五組詩學裝備商人

| Gear Level | 裝備系列 | NPC | 區域 | NPC Base ID |
|---:|---|---|---|---:|
| 50 | Ironworks | Auriana | Mor Dhona | 1008119 |
| 60 | Shire | Hismena | Idyllshire | 1012228 |
| 70 | Scaevan | Enna | Rhalgr's Reach | 1019450（alternate 1036847） |
| 80 | Cryptlurker | Aymark | Eulmore | 1027564（alternate 1031408） |
| 90 | Credendum | Cihanti | Radz-at-Han | 1037301 |

### Gear planner / exchange workflow

- Gear planner 依 Combat Job、Gear Level、Equipment Slot 篩選；使用穩定的 Item ID，顯示名稱讀取遊戲資料語言。
- 已勾選裝備會指派至正確的內建 Poetics vendor profile。
- 跨 NPC workflow 依需要兌換的系列安排商人，使用 Lifestream 前往區域與 VNAV 接近 NPC。
- Currency Exchange 有 Weapons、Armor、Accessories 等不同頁面，程式有切頁邏輯。
- InclusionShop 商品使用 AgentInclusionShop 資料選擇對應分類／子頁。
- 自動兌換及 Developer Mode 測試都必須先檢查商品、背包持有量、可用詩學與保留量。
- 購買後必須驗證背包數量增加，才可以回報成功。
- Developer Tools 有全域勾選裝備測試入口：`TEST ALL CHECKED GEAR — ALL VENDORS`；Gear 頁也保留同一入口。
- 全域測試會花費真實詩學，不是模擬器；使用者應先只選一件物品測試。
- Farming 在門檻觸發後完成目前 duty 並停止繼續 re-queue，兌換完成後不會自動重啟 farming。

---

## 4. 歷史購買 Bug 與目前 v0.0.42 修正

### 使用者回報與證據

- 使用者在 v0.0.36 遊戲內測試後，傳來原生 Currency Exchange 確認畫面。
- 選中的商品是 **Augmented Ironworks Brais of Aiming**。
- 遊戲彈窗顯示：`Exchange 0 Allagan tomestones of poetics for the following item?`
- 使用者確認沒有成功購買。
- 因此 v0.0.36 不能視為成功完成交易；畫面有跳出確認視窗不等於交易成功。

### v0.0.37 已做的程式修正（保留作為歷史）

1. **Currency Exchange callback 參數**
   - 原先程式將 quantity 送為 `AtkValueType.UInt`，而可比對的 Currency Exchange 實作使用 `Int 0`、`UInt callback row`、`Int quantity`。
   - callback 改為 `addon->FireCallback(3, values, true)`，即傳入正確的數量型別與 close flag。
2. **商品列防呆**
   - 零成本商品列不加入可購買清單。
   - 重複 Item ID 或重複 callback index 的可疑資料列會被拒絕。
   - 發出購買請求前再次檢查價格，價格為 0 就不送出 callback。
3. **真正的確認視窗辨識**
   - Poetics Currency Exchange 使用帶商品資料的 `SelectYesno`，先前只監控 `ShopExchangeItemDialog` 不足以處理使用者截圖中的視窗。
   - v0.0.37 改為辨識 `SelectYesno`。
   - v0.0.37 原本錯誤地要求 22-value dialog layout；此判斷已在 v0.0.39 修正，實際 item-bearing SelectYesno layout 為 16 AtkValues。
   - 彈窗成本必須等於 live offer 成本 × 請求數量，否則不按 Yes。
   - 0 成本、商品不符、貨幣不符、價格無法解析或 layout 不符時，不會自動確認。
4. **UI event dispatch**
   - ButtonClick event 必須屬於正確 addon 的 event listener，避免把另一個視窗的 event 派送到目前的按鈕上。
5. **其他確認視窗**
   - 獨立的 `ShopExchangeItemDialog` 保留自己的確認處理。
   - `ShopExchangeCurrencyDialog` 若出現，因數量 layout 尚未獨立驗證，目前採取保留視窗、不自動確認的 fail-closed 行為。

### v0.0.39 尚未完成的事

- v0.0.39 已修正 16-value SelectYesno layout、貨幣單複數比較與實際按鈕事件派送，並通過 CI。
- **尚未取得使用者回報，證實 v0.0.39 已自動按下 Yes、成功購買並使背包數量 +1。**
- Accessories 分頁未跳出確認視窗的情況也尚未由使用者用 v0.0.39 驗證。
- 不可宣稱購買已修好；目前只能說程式修正與 CI 成功，等待遊戲內驗證。

---

## 5. 下一次遊戲內測試計畫（優先順序）

1. 透過自訂 repo 更新至 v0.0.42，確認插件標題顯示 `v0.0.42`。
2. 只勾選一件 Armor 裝備，優先重測使用者截圖中的 **Augmented Ironworks Leg Guards of Aiming**。
3. 執行 Developer Tools 的 `TEST ALL CHECKED GEAR — ALL VENDORS`，觀察原生視窗是否自動按 Yes。
4. 確認詩學餘額減少 345，背包中該裝備數量增加 1；只看到彈窗不算成功。
5. 再單獨勾選一件 Accessories，例如 **Augmented Ironworks Earrings of Healing**，檢查 Accessories 分頁是否切換、是否跳出正確價格的確認視窗，以及能否購買。
6. 若仍失敗，保留 Developer Tools 三個狀態（Vendor interaction、Purchase engine、Live shop reader）、原生確認視窗截圖及 Dalamud log。
7. Armor 與 Accessories 單件都成功後，才測多 NPC 全域清單與詩學門檻觸發流程。

---

## 6. AI 開發工作規範（每個新對話都必須遵守）

### 開始工作前

- 先讀本檔，不能只看聊天摘要。
- 重新查 GitHub 的 active branch HEAD、PR 狀態、最新 Actions、Release、pluginmaster.json。
- 修改前必須 fetch 該檔案最新內容與 SHA；不可使用過期檔案內容直接覆蓋。
- 先確認目前工作分支。除非使用者明確要求，不要把舊版 main 當作 v0.0.42 的程式碼工作線。
- 不可憑印象宣稱某功能已實測。分清楚「程式已實作」、「CI 已通過」、「使用者遊戲內已驗證」。

### 工作過程中

- 每完成一個重要程式修改、修 bug、CI 結果、release 或使用者遊戲測試，就應更新本檔。
- 記錄精確日期時間（Asia/Taipei）、branch、commit SHA、改動檔案、CI run、release URL，以及哪些部分仍未驗證。
- 發生 build failure 時，記錄錯誤摘要、修正 commit 與最後成功的 CI run；不要把失敗紀錄刪掉。
- 使用者提供新截圖或測試結論時，將觀察結果與實際版本一起記錄。
- 不可在未驗證 ZIP、Release 與 pluginmaster 更新前宣稱「已發布」。

### 每個工作階段結束前

- 更新本檔「目前狀態」及「下一步」。
- 在下方「Append-only Session Log」追加一筆紀錄，不要刪除舊紀錄。
- 將本檔 commit 至 GitHub。
- 若有需要，在 active development branch 的 README 保留本檔連結，讓下一個對話容易找到。
- 最後向使用者回報本次紀錄的 GitHub 連結與 commit SHA。

### 不可做的事

- 不可只把重要工作留在聊天記錄。
- 不可覆寫或刪除既有 session log。
- 不可把 build success 當成 in-game purchase success。
- 不可在價格為 0 或交易內容未核實時自動按確認。
- 不可未確認當前分支就直接改 main。
- 不可為了讓 log 看起來完整而編造測試結果。

---

## 7. 目前狀態速查表

| 項目 | 狀態 | 說明 |
|---|---|---|
| Active source | v0.0.49 implemented | Branch `fix/threshold-exchange-resume-loop`, HEAD `60eb359a01edab85c336b378a382207836b32a2f` |
| PR #9 | Open / Draft | Base `test/v0.0.47-currency-exchange-callback`; not merged |
| Explicit workflow outcomes | Implemented | Threshold resume uses `Completed` / `NoWork` enum results; failures remain paused |
| .NET 10 / Dalamud API 15 build | Passed | GitHub Actions run 49681586344 on the active branch HEAD |
| Testing package | Passed | v0.0.49 artifact 121,485 bytes; SHA-256 recorded above |
| GitHub Release | Published | `poetics-v0.0.49` |
| GuildhestLooper pluginmaster | Updated and re-read | AssemblyVersion / TestingAssemblyVersion 0.0.49.0; API levels 15; all links point to v0.0.49 |
| GuildhestLooper mirror workflow | Passed | Legacy embedded v0.0.14 still verifies/builds; workflow 49682632165 validates the standalone v0.0.49 listing |
| Known-good purchase path | User-confirmed | One actual single-item purchase succeeded on v0.0.47; v0.0.49 does not change that core |
| Multi-item / cross-vendor exchange | Pending in-game validation | Verify Armor, Accessories, multiple items and all required vendor locations |
| Threshold-triggered farm → exchange → resume | Pending in-game validation | Verify the same NPC Support or Party Duty Finder mode resumes |
| No-work and failure paths | Pending in-game validation | Confirm no-missing-items resumes once and failed/cancelled exchange remains paused |

---

## 8. Append-only Session Log


### 2026-12-15 18:18 Asia/Taipei — v0.0.39 still stuck; v0.0.40 native callback and state-machine repair

- User explicitly reported v0.0.39 still fails and remains stuck at purchase confirmation. This invalidates the prior assumption that merely changing the SelectYesno layout and registered event dispatch was sufficient. Do not claim v0.0.39 fixed in-game purchasing.
- Re-opened the exact active branch source and traced both automatic global-test and individual Developer purchase state machines.
- Confirmed a second state-machine defect in `TickAutomaticPurchase`: after request callback `FireCallback(..., close: true)`, the game may close/replace the parent Currency Exchange addon while the native SelectYesno confirmation is being handled. The previous method checked `!shopReader.IsShopOpen` before entering `WaitingForConfirmation` / `WaitingForInventory` and could stop the state machine before it handled the confirmation. v0.0.40 moves that guard to the idle/next-purchase phase only; confirmation and inventory phases continue without the parent shop window.
- Confirmed a click acknowledgement defect: v0.0.39 considered an addon `ReceiveEvent` dispatch successful even though this does not prove the SelectYesno callback ran. v0.0.40 invokes the native `AddonSelectYesno.FireCallbackInt(0)` directly, only after item ID (raw or +500,000), localized item name, currency and exact total price have all passed validation. The callback's bool result is logged and surfaced.
- Added support for `AtkValueType.WideString` when reading the item name at SelectYesno value 15.
- Added post-confirmation diagnostics: while waiting for inventory, the plugin refreshes the confirmation addon state and distinguishes (a) callback returned true but SelectYesno remains open, from (b) prompt closed but inventory did not increase. It does not repeat the purchase callback.
- Currency Exchange Armor / Accessories radio tab selection now uses `AtkComponentRadioButton.SetActive()` commit path after the registered event dispatch, mirroring established Dalamud plugin patterns (e.g. GuildLeve sets IsSelected then calls SetActive). Result is logged and status includes event-dispatch / SetActive results.
- Modified files: `InclusionShopReader.cs`, `ExchangeProfileManager.cs`, `PoeticsFactory.csproj`, `PoeticsFactory.json`, `Plugin.cs`, `MainWindow.cs`, `.github/workflows/build.yml`, `README.md`, `CHANGELOG.md`.
- Code commits include `77e596367d4f08051f837d8d0fa08edae086bc60` (direct native Yes callback + WideString), `dabed4c0a5034a7c6a04e5fff20f844d61833191` (shop-close-safe confirmation/inventory phases), `5f9e93e3421af102585a099ba622fa0a223f2538` (radio SetActive), then version/docs up to `1dd07b223f484932a350f1255cb91d5231ef3113`.
- Final v0.0.40 push build run `49518190451` completed successfully on SHA `1dd07b223f484932a350f1255cb91d5231ef3113`; .NET 10 build, package verification, ZIP upload, tag move and GitHub Release creation all succeeded.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.40>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.40/poetics-factory-latest.zip>, 128,156 bytes.
- GuildhestLooper custom manifest updated to `0.0.40.0` in commit `e245d84e8ac1bb618b2d7428da9ce0a7dc0f408c`; Install / Update / Testing all point to v0.0.40 ZIP.
- PR #3 remains Open / Draft / not merged; head `1dd07b223f484932a350f1255cb91d5231ef3113`.
- User's actual v0.0.39 failure must be treated as confirmed regression/unfinished behaviour. v0.0.40 must be tested in game; specifically confirm: (1) prompt exact item and cost, (2) plugin status reports native callback return true, (3) confirmation disappears, (4) inventory count increases. If it still fails, collect the status reason and Dalamud logs; do not blindly bump another version.

### 2026-12-15 18:08 Asia/Taipei — v0.0.39 SelectYesno purchase stall and Accessories tab fix

- User supplied a new in-game screenshot. Currency Exchange Armor page is selected, and the native prompt explicitly reads `Exchange 345 Allagan tomestones of poetics for the following item?` for **Augmented Ironworks Leg Guards of Aiming**. The user reports that they did not press anything and the plugin did not confirm/purchase it. They also report that when the checked item is on other pages such as Accessories, no confirmation dialog appears.
- Root cause #1 confirmed from official FFXIVClientStructs source for `AddonSelectYesno`: generic yes/no uses 12 AtkValues; the item-bearing `CollectibleAtkValues` layout has 16 AtkValues, with marker at index 12, Item ID at 14 and ItemName at 15. v0.0.38 incorrectly required exactly 22 values, so it rejected the real prompt every tick and never pressed Yes. Source inspected: <https://github.com/aers/FFXIVClientStructs/blob/7032db42d8ba803df288fd34d070a035c44abe85/FFXIVClientStructs/FFXIV/Client/UI/AddonSelectYesno.cs>.
- Root cause #2: Item sheet currency name may be singular `Allagan Tomestone of Poetics`, while the English confirmation prompt says plural `Allagan tomestones of poetics`. Previous exact text matching rejected the visible 345- / 280-Poetics prompt.
- Root cause #3 (likely relevant to Accessories): the UI event helper required `AtkEventType.ButtonClick`; registered radio-tab controls may use another event kind (e.g. MouseClick). The helper now dispatches the event actually registered on the target node for the owning addon, without mutating a copied event. The Yes action has native `FireCallbackInt(0)` fallback, but only after all item, currency and price validation passes.
- Implemented in `InclusionShopReader.cs`:
  - Accepts item-bearing SelectYesno AtkValuesCount >= 16, requires the collectible marker at index 12, reads item ID index 14 and item name index 15.
  - Accepts raw Item ID or the documented +500,000 encoding, only if normalized localized item name also matches.
  - Reads prompt from the native PromptText node.
  - Parses total cost after the English word `Exchange`, and allows English singular/plural Tomestone wording while still requiring expected currency identity and exact cost.
  - Uses actual registered node event type for tabs/buttons; falls back to SelectYesno callback 0 only when the validated Yes button event cannot be dispatched.
- Version bumped to v0.0.39 / AssemblyVersion 0.0.39.0. README, CHANGELOG and Release body updated. Source commit: `4f9e2ab7807a1df350921adfc55f6c9fadac4b6c`; later version/docs commits currently headed by `cd8a380e10a201650912b1e097dd5c24f0dab8da`.
- Latest push CI run `49515189145` on SHA `cd8a380...` was in progress at the time of this log update. Some earlier concurrent push runs were cancelled by workflow concurrency; do not treat them as failures of the code itself. Wait for run 49515189145 and verify full build/package/release.
- After CI success: verify Release v0.0.39 ZIP; update GuildhestLooper/main/pluginmaster.json to 0.0.39.0; update PR #3 body; update this log with exact run/asset size/manifest commit.
- In-game test priority: first retest the Armor case where the 345-Poetics confirmation is visible; expected action is auto-click Yes then inventory +1. Next test a single Accessories item (Earrings) and confirm the Accessories tab selection produces a prompt and completes the same verification. Do not claim either is fixed until user verifies inventory +1.

### 2026-12-15 17:24 Asia/Taipei — 建立長期 AI 交接紀錄

- 使用者明確要求：因為 ChatGPT 對話可能達到長度上限，必須在 GitHub 持續留下 AI LOG，讓新對話能延續開發。
- 建立本檔作為 Poetics Factory 的 canonical handoff log，放在 repository 的預設 `main` 分支以便長期保留。
- 初始查證：開發分支 HEAD 為 `e4e42e41f0920db97f5600e3996f8b15c3d41a74`；v0.0.37 Release 與 ZIP 已存在。
- PR #3 當時為 Open / Draft，尚未合併；main source code 為 v0.0.14，因此 main 不是目前程式開發線。
- 已查證 GuildhestLooper 自訂 repo 的 PoeticsFactory manifest 指向 v0.0.37.0。
- CI run 49506428078 成功；使用者尚未回報 v0.0.37 在遊戲內成功購買。


### 2026-12-15 17:27 Asia/Taipei — 導入 README 交接入口與文件更新排除

- 將 canonical `AI_LOG.md` 連結加入 `main/README.md` 與 active development branch 的 `README.md`。
- main README commit：`3751b8fd936ae49bf3d2689efc2d1dd6d0fd1f43`。
- active branch README commit / current HEAD：`7e0f9cf9a9525b45bfb6db59610a6f7874c62cf7`。
- README-only branch build runs 49507894181 與 49507884247 均成功；v0.0.37 Release ZIP 被重新封裝，最新資產大小 124,111 bytes。
- 修改 main 的 `.github/workflows/poetics-factory-testing.yml`，對 AI_LOG / README / CHANGELOG 文件更新設定 `paths-ignore`，避免後續只追加 AI log 時觸發舊版 main 的測試封裝。
- main workflow run 49508100201 是 workflow 檔本身變更所觸發，執行舊版 main 的 v0.0.14 build/release；它不代表 v0.0.37 來源更新，也不會改 GuildhestLooper 的 v0.0.37 pluginmaster URL。純 AI_LOG / README / CHANGELOG 更新已被 paths-ignore 排除。
- 最新 v0.0.37 Release URL 與 GuildhestLooper pluginmaster 仍指向相同版本。
- v0.0.37 遊戲內購買驗證仍等待使用者回報。

### 2026-12-15 17:56 Asia/Taipei — v0.0.38 no-purchase after Accessories tab selection

- User provided a new in-game screenshot. Global plan contains 1 checked item across 1 vendor: **Augmented Ironworks Earrings of Healing** (Auriana / Ironworks, Lv.50).
- Currency Exchange UI visibly shows the Accessories tab selected, 8 accessory offers including Earrings of Healing, each priced 280 Poetics; visible currency balance is 616. Developer Tools reports `Shop open: YES`, `Confirmation open: NO`, and the workflow status remains at selecting the Currency Exchange Accessories page. No purchase callback/confirmation action occurred.
- Code-path analysis: `VendorShopOpener.Tick` only sets `ShopReady = true` when `shopReader.Listings.Any(x => x.ItemId == requestedItemId)`. The screenshot shows the page visually selected but the reader never resolves the expected Item ID; therefore the global workflow remains in the vendor-opening/traveling phase and never hands off to `StartAutomaticPurchaseCore`.
- Identified likely client-layout cause: `ShopExchangeCurrency` AtkValue arrays can use the standard offsets (Item ID 1066 / cost 456 / callback row 1310) or a variant shifted two slots earlier (1064 / 454 / 1308). Independent community plugin source also implements both and selects whichever returns more rows: <https://github.com/Senither/AutoWeeklyCap/blob/979787361f5eaa0110e24a0c0826ad5d36e40797/AutoWeeklyCap/Helpers/ShopHelper.cs>.
- Implemented dual-layout parsing in `InclusionShopReader.cs`: parse both layouts, prefer whichever contains the exact expected Item ID, otherwise score valid game items/equipment/supported Poetics items. Use the selected layout's callback row index for subsequent purchase.
- Added detailed Currency Exchange log output containing both candidate row counts/scores, target match state, selected layout and parsed offer tuples (Item ID, name, price and callback row).
- Added vendor opener timeout diagnostics in `VendorShopOpener.cs` containing expected Item ID and all parsed offers.
- Changed automatic purchasing in `ExchangeProfileManager.cs` so a missing Currency Exchange target stops with explicit diagnostics rather than silently skipping the item.
- Added live workflow diagnostics in `DeveloperWindow.cs`: Vendor interaction, Purchase engine and Live shop reader statuses.
- Version bumped to v0.0.38 / AssemblyVersion 0.0.38.0. Release URL: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.38>; ZIP URL: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.38/poetics-factory-latest.zip>.
- v0.0.38 code commit / successful push build: `09d56f511ea442b1f20357d6c346ad5b03c2ec3e`; CI run `49512162933` passed including package and Release upload. PR validation run `49512167697` also passed.
- Subsequent change `cd55d2b26671e354a9704892b424df19efe56534` only updates static release notes to document the dual-layout fallback; push and PR builds were in progress at last check. Verify latest build before saying final zip is rebuilt from that exact SHA.
- GuildhestLooper custom repo manifest updated to 0.0.38.0 in commit `912b46b5bcd295ddcd0ec9442c75938e62e0a822`; all Install / Update / Testing links point to v0.0.38 ZIP.
- PR #3 remains Open / Draft / not merged. Latest head expected `cd55d2b...`.
- In-game outcome remains **unverified**. User must retest the same one-item Gear plan. Expected successful diagnostic: selected layout should show `target [itemId] matched`, Vendor opener should reach ShopReady, Purchase engine should show `Requested ...`, then non-zero SelectYesno price verification and inventory +1. If it still stops, ask for full Developer Tools screenshot showing the three new status fields and Dalamud log entries `Currency Exchange layout scan` / `Currency Exchange page did not resolve expected item`.

### 2026-12-15 18:00 Asia/Taipei — v0.0.38 final build/release verification

- Confirmed final push workflow run `49512577328` completed successfully on branch `test/v0.0.21-vnav-vendor-approach`, SHA `cd55d2b26671e354a9704892b424df19efe56534`.
- All steps passed: .NET 10 setup, Dalamud API 15 install, restore/build, package verification, testing artifact upload, testing tag update, and GitHub Release upload.
- Final Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.38>.
- Final ZIP asset: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.38/poetics-factory-latest.zip>, size 126,322 bytes.
- GuildhestLooper/main/pluginmaster.json was verified at `0.0.38.0` with Install / Update / Testing all pointing to the v0.0.38 ZIP (manifest commit `912b46b5bcd295ddcd0ec9442c75938e62e0a822`).
- PR #3 is still Open / Draft / not merged, with head SHA `cd55d2b26671e354a9704892b424df19efe56534`.
- The exact Accessories no-purchase game scenario remains unverified. Next user test: update to v0.0.38, repeat the single checked `Augmented Ironworks Earrings of Healing` workflow. Confirm the shop reader reports the expected Item ID matched and which AtkValue layout was selected; then confirm purchase request, non-zero SelectYesno cost and inventory +1.


### 2026-12-15 18:12 Asia/Taipei — v0.0.39 release verified and custom repository updated

- Final push CI run `49515189145` succeeded on branch `test/v0.0.21-vnav-vendor-approach`, SHA `cd8a380e10a201650912b1e097dd5c24f0dab8da`. All steps passed: SDK/API setup, dotnet build, packaged plugin validation, artifact upload, testing tag move and GitHub Release upload.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.39>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.39/poetics-factory-latest.zip>, 127,464 bytes.
- Custom repository `GuildhestLooper/main/pluginmaster.json` updated and verified at `0.0.39.0`; Install / Update / Testing all reference the v0.0.39 ZIP. Manifest commit: `f1eb09f10034d64a4f89ca39e3a74f8cf8a0df62`.
- PR #3 remains Open / Draft / not merged; head SHA `cd8a380e10a201650912b1e097dd5c24f0dab8da`.
- User still needs to validate the Armor 345-Poetics confirmation auto-click + inventory increase, then separately validate Accessories tab request and purchase. CI success is not in-game purchase success.


### 2026-12-15 18:27 Asia/Taipei — v0.0.40 release verified; waiting for in-game proof

- Confirmed Actions run `49518190451` completed `success` on SHA `1dd07b223f484932a350f1255cb91d5231ef3113`; restore/build, plugin package verification, artifact upload, testing tag move and Release upload all succeeded.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.40>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.40/poetics-factory-latest.zip>, 128,156 bytes.
- `GuildhestLooper/main/pluginmaster.json` verified at `0.0.40.0`, Install / Update / Testing point to v0.0.40 ZIP; manifest commit `e245d84e8ac1bb618b2d7428da9ce0a7dc0f408c`.
- PR #3 remains Open / Draft / not merged, head SHA `1dd07b223f484932a350f1255cb91d5231ef3113`.
- User must now test v0.0.40: Armor single-item test, verify callback true + prompt closes + Poetics decreases + inventory +1; then separately one Accessories item. No in-game fix is claimed yet.


### 2026-12-15 18:33 Asia/Taipei — audit: Developer TEST ALL is wired to the real purchase callbacks

- User questioned whether Developer Mode test actually contains a real buy-item function, suspecting it may only navigate/show UI. Audited the current active branch source (v0.0.40, branch HEAD at audit start `1dd07b223f484932a350f1255cb91d5231ef3113`).
- **Confirmed: `TEST ALL CHECKED GEAR — ALL VENDORS` is not a simulation.** The button in `DeveloperWindow.cs` calls `StartGearExchangeWorkflow(developerMode: true)`.
- `StartGearExchangeWorkflow(true)` builds a list of built-in Poetics vendor profiles containing enabled, supported, missing items and starts the vendor route.
- Once the vendor shop is ready, `TickVendorShopOpener()` calls `StartAutomaticPurchaseCore(gearWorkflowDeveloperMode, ...)`. With Developer Mode true, `allowDeveloperMode:true` explicitly passes the mode guard, creates the real item purchase queue and sets `automaticPurchaseRunning = true`.
- `Plugin.DrawUI()` is subscribed to `pluginInterface.UiBuilder.Draw`. Each UI draw tick runs `TickVendorShopOpener()`, `TickDeveloperPurchase()`, `TickAutomaticPurchase()`, and `TickGearExchangeWorkflow()`; the multi-vendor purchase queue therefore has an actual per-frame state-machine update.
- `TickAutomaticPurchase()` iterates the queue, resolves the live offer, calculates missing quantity and expected Poetics cost, checks reserve and inventory, then calls `shopReader.TryRequestPurchaseConfirmation(itemId, quantity, ...)`.
- `InclusionShopReader.TryRequestPurchaseConfirmation()` for Currency Exchange calls the native game addon callback `ShopExchangeCurrency.FireCallback(3, values, true)` with `Int 0`, `UInt callback row`, and `Int quantity`. This is a real game exchange request, not a pretend UI status.
- The same shared purchase path then waits for `SelectYesno` and calls `TryConfirmPurchaseDialog()`; v0.0.40 invokes native `AddonSelectYesno.FireCallbackInt(0)` only after item ID/name, Poetics currency and exact total price validation.
- The single-item `Test exchange ×1` and `Request exchange for this item` buttons instead use `TryRequestDeveloperListingPurchase` / `TryRequestDeveloperPurchase` → `TryStartDeveloperPurchase` → the same low-level `TryRequestPurchaseConfirmation()` / `TryConfirmPurchaseDialog()`. They also perform actual inventory verification.
- **Important distinction:** source inspection proves the Developer test is wired to the game's actual buy request and confirmation callback; it does NOT prove that the user's game client accepted the request or that an item was delivered. User has reported v0.0.39 prompt sticking. v0.0.40 native callback path has not yet been confirmed in game.
- Diagnosis from user's observed behaviour: when a native confirmation window appears, the low-level purchase request has already run. A stall at that point is downstream of the request (confirmation callback, callback result or game acknowledgement), not evidence that the test button lacks a purchase function. When Accessories produces no prompt, failure is earlier (page selection/live listing/request).
- No code changes or new release were made in this audit. Next evidence required on v0.0.40: Developer Purchase / Automatic Purchase status showing request, callback result, prompt close, Poetics balance change and inventory +1. Do not claim in-game purchase success based solely on code or CI.


### 2026-12-15 19:00 Asia/Taipei — v0.0.41 independent purchase-flow repair

- User asked whether the assistant could solve the persistent purchase failure independently. The code was re-audited rather than asking the user to repeat tests before making further changes.
- User's known failures: v0.0.39 still remained at the Armor SelectYesno prompt; v0.0.40 still did not complete purchase; Accessories could fail to open the purchase prompt; the global all-checked workflow might not continue through multiple items.
- Compared Poetics Factory with other Dalamud implementations, especially `Roxyz0501/KeyboundPilot`:
  - `KeyboundPilot/LoopGameUi.cs` explicitly locates the `AtkEventType.ButtonClick` event whose listener belongs to the current addon, copies the event, sets `NextEvent = null`, clears transient flags and calls `ReceiveEvent`.
  - `KeyboundPilot/ExchangeShop.cs` uses that helper on the actual `AtkComponentRadioButton` as `ComponentType.RadioButton` to switch Currency Exchange tabs, and uses the same click helper on `AddonSelectYesno.YesButton`.
  - This exposed a concrete defect in v0.0.40: Poetics Factory's helper iterated until it found the first event whose listener was the current addon but did **not** check that its event type was `ButtonClick`. It could therefore dispatch MouseOver/MouseClick/another event and still return true. It also changed `radio->IsSelected` and called `SetActive()`, which does not guarantee the game's page-change callback fired.
- v0.0.41 `InclusionShopReader.cs` changes:
  - Replaced the helper with an exact addon-owned `ButtonClick` dispatcher.
  - Validates addon visibility/readiness, component readiness/type, owning addon listener, node visibility, event type, listener, non-global state and parameter bounds.
  - Copies the registered event, detaches NextEvent, clears transient flags and invokes the exact listener ButtonClick.
  - Armor/Accessories tabs now use the actual registered ButtonClick of the radio component; removed direct IsSelected/SetActive mutation.
  - SelectYesno uses the actual YesButton ButtonClick, with native callback 0 only when the button has no registered click event. Exact item ID (raw or +500,000), localized item name, currency wording and total cost validation remain required.
  - Confirmation prompt text is read with `SeString.Parse(PromptText.NodeText.AsSpan()).TextValue`.
- v0.0.41 `ExchangeProfileManager.cs` changes:
  - Removed per-tick `TryRecordTargetIsSelectedVendor()` from the already-started automatic purchase state machine. The target and selected vendor are validated before the purchase queue starts, then the workflow remains bound to the captured profile ID. This avoids stopping confirmation/inventory verification if the game clears or changes the NPC Target while opening SelectYesno.
  - When a purchase succeeds and the parent Currency Exchange closes, the same-vendor queue finds the next still-missing enabled item, calls `vendorShopOpener.TryStart(profile, nextItemId)`, waits for the reopened shop and then continues the purchase queue. If no items remain, the queue completes normally.
  - The existing reserve, price, inventory gap and post-purchase inventory increase checks remain.
- v0.0.41 `DeveloperWindow.cs` clarifies that global `TEST ALL CHECKED GEAR — ALL VENDORS` uses the shared Automatic Purchase state machine; the separate Developer Purchase status belongs only to single-item tests.
- Modified files: `InclusionShopReader.cs`, `ExchangeProfileManager.cs`, `DeveloperWindow.cs`, `PoeticsFactory.csproj`, `PoeticsFactory.json`, `Plugin.cs`, `MainWindow.cs`, `README.md`, `CHANGELOG.md`, `.github/workflows/build.yml`.
- Source and version/docs changes were committed in one final commit on active branch: `53d2a213f0a447aa4bc96e471b881832bd903a10`. Previous code commits include `c9a87d2d7b9356083a27b5c95569428c6268f64e` (exact ButtonClick helper and tab/Yes changes), `ebdb3932c6bbaf914d3be9e8a936562677708ae5` (remove per-tick target guard), `f20f139c346d22a03e994ed611b34b7346407476` (same-vendor shop reopen), and `da8c6ab5c520642b27c80a3714d2708203764e7d` (Developer UI status distinction).
- CI run `49523777709` succeeded on SHA `53d2a213f0a447aa4bc96e471b881832bd903a10`. All steps passed: Setup .NET 10, install Dalamud API 15, restore/build, package verification, testing artifact upload, tag update and GitHub Release upload.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.41>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.41/poetics-factory-latest.zip>, 128,837 bytes.
- GuildhestLooper custom manifest updated and verified at `0.0.41.0` in commit `f6266f8eecb23daed4c3782c4df0a2201e848c61`; Install / Update / Testing all point to v0.0.41 ZIP.
- PR #3 remains Open / Draft / not merged; head SHA `53d2a213f0a447aa4bc96e471b881832bd903a10`.
- **In-game status remains unverified.** This release contains fixes for concrete code-path defects, and CI is green, but only the user's live client can prove the actual radio tab callback, Yes click, purchase acknowledgement and inventory delivery. Next tests: one Armor item, one Accessories item, then multiple same-vendor items (verify shop reopen), then cross-vendor items and threshold trigger. Require Poetics balance decrease and inventory +1; do not equate CI with game purchase success.

### 2026-12-15 19:20 Asia/Taipei — v0.0.42 native click payload fix; user's manual click proves plugin-side fault

- New direct user evidence: the plugin opened the native Poetics exchange confirmation but did not buy. The user then physically clicked the same native Yes button with the mouse and the purchase succeeded.
- This is strong comparative evidence that the game's native store/transaction can complete and that the remaining fault lies in Poetics Factory's simulated UI-click path. Do not continue blaming the game or server transaction.
- Re-audited the v0.0.41 event dispatch implementation against active Dalamud plugin implementations. The v0.0.41 helper copied the correct registered `ButtonClick`, but then destructively changed the event before dispatch:
  - `click.NextEvent = null`
  - `click.State.ReturnFlags = 0`
  - `click.State.StateFlags = 0`
- A current ChokeAbo native button helper and other implementations copy the registered `AtkEvent` then pass the full copy to its owning addon's `ReceiveEvent` without clearing those fields. The synthetic click must preserve the full native payload.
- v0.0.42 `InclusionShopReader.cs`:
  - Removed all mutations of `NextEvent`, `StateFlags`, and `ReturnFlags`.
  - Passes the original full event copy to `selectedEvent->Listener->ReceiveEvent(AtkEventType.ButtonClick, ..., &click, &eventData)`.
  - Retains exact component type, node visibility, listener ownership, event type, non-global event and unique event-registration checks.
  - Adds detailed diagnostics for each registered event: type, listener match, global flag and parameter; also logs addon ID, node ID, component type, click parameter, state flags and return flags.
  - Applies to Armor/Accessories Currency Exchange tabs, native SelectYesno Yes button and the separate item-exchange confirmation button.
- The v0.0.41 code fixes remain: purchase state machine no longer requires the NPC Target after a request; same-vendor exchange is reopened when more queued purchases remain after the game closes the shop.
- Modified files for v0.0.42: `InclusionShopReader.cs`, `PoeticsFactory.csproj`, `PoeticsFactory.json`, `Plugin.cs`, `MainWindow.cs`, `README.md`, `CHANGELOG.md`, `.github/workflows/build.yml`.
- Code commits: `3585427f632edea3a36b3d2cacb7ef168cd6a10d` (preserve event payload); `b55df8260a4cd29395f403419dc19c09e1907133` (event-chain diagnostics); final version/docs commit `c0635640a5dc6b3e5d67737b495b6338120e1807`.
- Push CI run `49526361647` and PR CI run `49526375211` both succeeded on SHA `c0635640a5dc6b3e5d67737b495b6338120e1807`; .NET 10, Dalamud API 15, build, package verification, test artifact upload all passed; push build also moved the testing tag and published the Release.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.42>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.42/poetics-factory-latest.zip>, 129,187 bytes.
- GuildhestLooper custom plugin manifest updated and verified at `0.0.42.0` in commit `e81ea3796e7c05dfe937ced2feb118362ee1bd04`; Install / Update / Testing links all point to the v0.0.42 ZIP.
- PR #3 updated with v0.0.42 root-cause analysis and build/release evidence; remains Open / Draft / not merged. PR head SHA `c0635640a5dc6b3e5d67737b495b6338120e1807`.
- **In-game verification of the v0.0.42 automated click is still pending.** The user's mouse click is evidence that the native game transaction works when manually accepted; it does not yet prove the v0.0.42 synthetic event works. Next test: one checked Armor item; verify prompt closes, Poetics decreases and inventory +1. If it still fails, capture the new event-chain log (lines starting `Dispatching native ButtonClick` / `No usable native ButtonClick`) to identify the actual handler and parameter. Do not claim success based on CI alone.


### 2026-12-15 — v0.0.43 Currency Exchange page-readiness fix from user video

- Reviewed the user's recording `FFXIV_20261215_192323.mp4`. It shows Poetics Factory v0.0.42, Auriana's Currency Exchange open on Accessories, eight live offers detected, target Item ID `8930` matched, currency balance `371`, but the workflow status remained at `Clicked the Currency Exchange Accessories tab ... waiting for the live offer list to refresh` and `Purchase engine: Automatic purchasing is idle.` The video ends with `Gear exchange workflow stopped by user.` It does not show a native purchase confirmation or Yes-button attempt, so it does not validate or invalidate the v0.0.42 Yes-click fix.
- Traced the hand-off: `TickVendorShopOpener()` starts the shared automatic purchase engine only after `VendorShopOpener.ShopReady` becomes true. In the Currency Exchange branch, `VendorShopOpener.Tick()` waited for `TrySelectCurrencyExchangeItemPage()` to report no tab change before it could mark the shop ready.
- Found the readiness weakness in `InclusionShopReader.TrySelectCurrencyExchangeItemPage()`: it relied on the native radio component's `IsSelected` flag even when the freshly refreshed live offer list already contained the exact planned Item ID. If the radio flag did not reflect the visible page, the opener could keep treating a correctly displayed page as a page switch in progress, leaving automatic purchasing idle.
- v0.0.43 fix: immediately after refreshing the Currency Exchange reader and identifying whether the target item is armor or an accessory, the method now checks whether the current live `Listings` contain the exact target Item ID. If so, it returns ready without dispatching another radio click. The exact item ID in the live shop data is authoritative for page readiness. Weapon-page logic remains unchanged.
- Retains v0.0.42's unmodified registered `AtkEvent` payload dispatch for Currency Exchange tabs and SelectYesno Yes, along with the event-chain diagnostics, purchase validation and inventory verification.
- Modified files: `InclusionShopReader.cs`, `PoeticsFactory.csproj`, `PoeticsFactory.json`, `Plugin.cs`, `MainWindow.cs`, `README.md`, `CHANGELOG.md`, `.github/workflows/build.yml`.
- Source commit: `fd21e400f1b32ec30474e0483cbecd6836a2ce6f` (`Fix Currency Exchange page readiness detection`).
- Push CI run `49531323453` and PR validation run `49531315980` both succeeded on the v0.0.43 source SHA. .NET 10 / Dalamud API 15 build and package verification passed; the push workflow completed the testing release flow.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.43>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.43/poetics-factory-latest.zip>.
- GuildhestLooper custom plugin manifest updated from v0.0.42 to v0.0.43 in the main branch; Install / Update / Testing links point to the v0.0.43 ZIP.
- PR #3 remains Open / Draft / not merged; branch head is `fd21e400f1b32ec30474e0483cbecd6836a2ce6f`.
- **In-game testing remains required.** The CI runs prove compilation and release packaging only. The next live check is one Accessories item: start the all-checked-gear workflow with that single item, ensure the shop moves to ready and the purchase confirmation appears, then verify Poetics decreases and inventory increases by one. Only after that can the v0.0.42 native Yes-button fix be evaluated in-game.


### 2026-12-15 — v0.0.44 purchase-core cleanup and native click refactor

- User requested removal of unnecessary test controls and duplicate code so the next live validation can focus only on the key purchase action.
- Removed `DeveloperWindow.cs` and its plugin registration/tick; removed Developer Mode state/gates, duplicate Developer Purchase state machine, single-item and live-offer test actions, manual test scan/refresh entry points, VNAV diagnostic-only buttons, unfinished Commands UI/configuration and unused gear-strategy UI/configuration.
- Preserved production features: gear search/planning and checkboxes, built-in vendor profiles, Lifestream/VNAV travel, NPC interaction/shop opening, Currency Exchange Weapons/Armor/Accessories switching, InclusionShop category/subcategory selection, Poetics threshold and reserve controls, farming workflow, Stylist integration, live shop/inventory status and stop controls.
- Consolidated immediate manual Gear execution and the Poetics threshold into the same production `StartGearExchangeWorkflow(out message)` entry point.
- Replaced the strict registered-`ButtonClick` event-list filter with the established native button replay pattern used by ECommons `ClickAddonButton` / Ocean Trip `AtkButtonClicker`: locate the event pointer on the actual button OwnerNode and pass the original pointer directly to the owning addon's `ReceiveEvent`. Removed the separate `FireCallbackInt(0)` fallback so there is one confirmation-click mechanism.
- Added `LoadedState == Loaded` and `IsFullyLoaded()` gating for Currency Exchange tab clicks, SelectYesno Yes and ShopExchangeItemDialog confirmation.
- Added transaction evidence: capture exact pre-purchase item count and Poetics balance; after Yes, require both the requested inventory increment and at least the exact expected Poetics deduction before counting a purchase.
- Added safe bounded retry: at most three Yes event dispatches, only while the same confirmation remains open and neither the target inventory count nor Poetics balance has moved. Once either signal changes, no further Yes dispatch is allowed.
- Source commit: `9e41acd77f4d98aacc7a555f98483307e9aede67`.
- Push CI run `49537639779` and PR validation run `49537631599` both completed successfully on that source SHA. Build/package CI passed; DeveloperWindow.cs is absent from the test branch tree.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.44>.
- ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.44/poetics-factory-latest.zip> (120,281 bytes).
- Custom GuildhestLooper plugin manifest updated to `0.0.44.0`; Install / Update / Testing URLs all point to the v0.0.44 ZIP.
- PR #3 remains Open / Draft / not merged; head SHA is `9e41acd77f4d98aacc7a555f98483307e9aede67`.
- **In-game purchase remains unverified.** CI proves compile/package only. The next test should check one missing item with sufficient Poetics, trigger the single production selected-gear exchange, and verify that the native confirmation closes, Poetics decreases by the exact price, and the target item count increases by one. Do not mark success from callback dispatch alone.


### 2026-12-15 21:12 Asia/Taipei — v0.0.47 Currency Exchange callback return fix and testing release

- User reported the purchase confirmation dialog remains open and the plugin status says the game rejected the Currency Exchange purchase callback.
- Started from the actual latest v0.0.46 branch `test/v0.0.46-eventdata-restore` at `14c64f1cd19743da5d391cc0be1b5f89e35791d4`; did not use the older v0.0.44-era branch.
- Root cause found in v0.0.46 `InclusionShopReader.TryRequestPurchaseConfirmation`: it treated `addon->FireCallback(3, values, true) == false` as a definitive rejection and returned before moving `TickAutomaticPurchase` into `WaitingForConfirmation`. The user's screenshot demonstrated the native item-bearing confirmation can nevertheless be opened by the game.
- Created `test/v0.0.47-currency-exchange-callback` from the v0.0.46 branch. Changed the Currency Exchange callback bool to diagnostic-only, logged its result, and allowed the existing purchase state machine to wait for the live confirmation dialog. The request is still sent once; no duplicate purchase request was introduced.
- Retained v0.0.46 safety: validate item-bearing SelectYesno layout, expected Item ID (including supported encoded form), localized item name, Poetics currency and exact total cost; use validated native Yes ButtonClick dispatch with the full AtkEvent and initialized non-null AtkEventData; require both exact currency deduction and inventory increase to count success.
- Updated version metadata to 0.0.47.0, corrected the in-game header from stale v0.0.44 to v0.0.47, and updated README, CHANGELOG and the release workflow.
- Build/package CI run `49547556500` succeeded, including manifest/package verification, artifact upload, testing tag move and GitHub Release creation.
- Release: <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.47>; ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.47/poetics-factory-latest.zip>.
- Updated GuildhestLooper `pluginmaster.json` to `0.0.47.0` and the v0.0.47 download URL in commit `43a069f43c96bdd372a342fdc76c75baca19e27a`.
- Live in-game transaction validation remains pending; do not claim the purchase is fixed until the native prompt closes, Poetics decreases by the expected cost, and the item enters inventory.


### 2026-12-15 21:14 Asia/Taipei — User confirmed v0.0.47 completed an actual in-game Poetics purchase

- User explicitly reported: 「幹 終於成功購買了」 after installing/testing v0.0.47.
- Treat this as the first confirmed successful live in-game purchase for the v0.0.47 Currency Exchange callback handoff fix. This supersedes the earlier "live in-game transaction validation pending" status for the basic single-purchase path.
- Confirmed by user: the plugin successfully completed the purchase. The v0.0.47 fix to treat Currency Exchange `FireCallback()`'s boolean return as diagnostic-only allowed the state machine to continue through the live confirmation flow.
- The build/package CI had already passed in run `49547556500`; testing release is `poetics-v0.0.47`.
- Scope of validation: one successful in-game purchase is confirmed. Do not yet claim multi-item queues, Accessories/Armor page switching, all five vendor tiers, multi-vendor routing, or threshold-triggered farming-to-exchange have all been validated unless the user separately confirms those scenarios.
- Next recommended validation: repeat with one Accessories item (e.g. Augmented Ironworks Earrings of Healing), then one Armor item, and only after those pass test a multi-item / multi-vendor queue.


### 2026-12-15 22:05 Asia/Taipei — v0.0.48 threshold exchange → automatic farming resume

- User requested the threshold workflow to resume farming automatically after the selected Poetics gear has been exchanged.
- Started from the actual v0.0.47 successful-purchase source branch `test/v0.0.47-currency-exchange-callback` at `a17f6dbe6ef88ae6695738a630cc8c0197ca1c38`, not the stale default `main` plugin source or v0.0.42-era development branch.
- Created `fix/threshold-exchange-resume-loop`.
- Modified `DutyAutomationController.cs`: preserve the active farming mode before stopping for threshold exchange; monitor the exchange continuation while farming is stopped; automatically call the normal validated `Start(mode)` path after `Gear exchange workflow completed.` is reported; force-refresh Poetics before resuming; re-arm threshold only when the live balance is below the configured threshold.
- A threshold with no checked missing gear resumes as a successful no-op. If exchange start fails, a vendor fails, or the workflow is cancelled, farming remains paused rather than skipping the exchange. An explicit `/pf stop` clears the pending resume.
- Updated v0.0.48 version metadata, UI version, plugin metadata, README, CHANGELOG and the build/release workflow. The workflow now targets this branch and publishes tag `poetics-v0.0.48` after successful build/package verification.
- Key code commit: `cc55c7c2fe58566a6027aa19fae7d7593b0d3281`; final workflow/release note commit at the time of this log: `6252e5900203c35a69968ab8ade830d98cee711f`.
- PR #9 opened as Draft against the v0.0.47 source branch: https://github.com/sif941025/PoeticsFactory/pull/9. Not merged.
- CI push run `49573083424` was still in progress at log time. Release, artifact and pluginmaster are pending CI result and post-build verification.
- Not yet validated in game. Required live test: start a known farming mode, trigger the threshold, verify current duty completes, verify every selected missing item is delivered and Poetics deducted, then verify the same farming mode queues/starts again. Also test no-missing-items no-op and an exchange failure path.


### 2026-12-15 22:20 Asia/Taipei — v0.0.48 CI and testing release completed

- Rechecked GitHub Actions run `49573083424` on branch HEAD `6252e5900203c35a69968ab8ade830d98cee711f`: completed with conclusion `success`.
- All steps passed: Setup .NET 10, install Dalamud API 15 development assemblies, Restore and build, verify packaged plugin, upload testing plugin package, move testing tag, create GitHub Release and upload package.
- Artifact `PoeticsFactory-v0.0.48` uploaded, 121,380 bytes; reported SHA-256 `70119acc4648141fe04356551e859878b6a5577445cb5f6e704c244e633c4ca8`.
- Testing release published at https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.48; ZIP at https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.48/poetics-factory-latest.zip.
- Updated and re-read GuildhestLooper `main/pluginmaster.json`: Poetics Factory `AssemblyVersion` and `TestingAssemblyVersion` are `0.0.48.0`; Install / Update / Testing URLs all point to the v0.0.48 ZIP. Manifest commit `285434507b1ba2c2ac2f953c7f91fbe069933796`.
- PR #9 remains Open / Draft / not merged. Source branch HEAD remains `6252e5900203c35a69968ab8ade830d98cee711f`.
- **Still awaiting user in-game validation.** The successful build/release does not prove the complete farming → threshold → multi-vendor exchange → same-mode resume loop. Test that sequence, and report whether the original NPC Support or Party Duty Finder mode resumes as expected. Also test the no-missing-items branch and a controlled exchange failure.

### 2026-12-16 08:22 Asia/Taipei — v0.0.49 explicit workflow outcomes and update-chain verification

- Started from the latest AI_LOG handoff and rechecked the active PR #9 branch, the v0.0.48 release state and its pending in-game validation.
- Updated `ExchangeProfileManager.cs` with stable machine-readable outcomes `NotStarted`, `Running`, `Completed`, `NoWork` and `Failed`. The threshold controller now resumes only after explicit `Completed` or `NoWork`; it no longer relies on English status-string comparisons. Removed the redundant no-work boolean.
- Kept the v0.0.47 purchase callback, exact item/currency/cost validation and inventory verification unchanged.
- Updated version metadata, UI label, README, CHANGELOG and release workflow to v0.0.49. Final source commit: `60eb359a01edab85c336b378a382207836b32a2f`; PR #9 remains Draft / open.
- GitHub Actions run `49681586344` passed build and package verification, uploaded artifact `PoeticsFactory-v0.0.49` (121,485 bytes; SHA-256 `744d885adecf47f83c33deb80bf2ee0f02d62fbd13550bb32bee12a738994a17`), moved the testing tag and published the v0.0.49 release.
- Updated only the PoeticsFactory entry in GuildhestLooper `main/pluginmaster.json` in commit `a893971b02409de3f15414ecca7b93dfb297f75a`. Re-read it and confirmed version 0.0.49.0, both API levels 15, IsTestingExclusive=false and all three download links matching the v0.0.49 ZIP.
- The first GuildhestLooper verification run `49682055290` failed on a stale equality requirement between the standalone pluginmaster release and its legacy embedded v0.0.14 mirror. Updated `.github/workflows/poetics-factory-testing.yml` in commit `2ebd103c47873d21cde67ddce5314ff246ec34ab` to verify the legacy mirror internally and validate the standalone release entry independently. The follow-up verification/build run `49682632165` succeeded.
- Live FFXIV validation remains outstanding: the full threshold → multi-vendor exchange → same-mode resume cycle, the no-work path and a failed/cancelled exchange have not been verified in game. Do not claim those paths are complete from CI alone.




### 2026-12-16 08:58 Asia/Taipei — v0.0.50 solo continuation and gear quantity planner

- Resumed from the v0.0.49 AILog/current branch and checked PR #9, the v0.0.49 release, the GuildhestLooper manifest, and its mirror-verification workflow before editing.
- User requested: allow starting from an already-running solo duty while blocking multiplayer duties; bulk select/clear the currently filtered gear list; add an editable per-item number of copies to acquire; decrement the remaining display after each verified acquisition; default to avoiding duplicate owned gear, with two rings permitted; allow disabling protection for extra copies.
- Implemented start-in-duty checks against The Porta Decumana's current content ID and the number of human party members. On an accepted in-progress start, the farming controller joins the current duty, initializes its boss approach safety gate, and avoids sending an entry message late.
- Added current-filter select-all and clear-selection actions, saved in one configuration write per bulk action.
- Added per-item remaining quantities. Automatic purchasing still requires the existing exact item/price/Poetics checks and a verified inventory increase; remaining count is derived from owned inventory, including equipped and Armory gear.
- Added default `ProtectOwnedGear=true`: maximum owned target is one per normal equipment item or two per ring. Disabling it allows additional copies. The guard applies to manual and threshold purchase queues. Migration now retains quantity targets and normalizes them to 0–999.
- Bumped plugin version, manifest, header, README, changelog and testing release workflow to v0.0.50.
- First push build run `49687245422` failed to compile because a needed local item lookup was removed and the filtered candidate list was treated as an array. Restored the lookup and used the list's Count property. Final push build run `49687601888` passed all build/package/release steps.
- Testing release published at <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.50>. Download: <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.50/poetics-factory-latest.zip> (125,250 bytes; SHA-256 `cefded0e45cf1fbcabc9af56ee48a04223a018504f5e6a9f44c2c24988dbe4e2`).
- Updated only the PoeticsFactory entry in GuildhestLooper `main/pluginmaster.json`, commit `60a0d51ed504f26b1e410fb48237a2d68f571e24`; all Install / Update / Testing URLs, version values and API 15 declarations were re-read. Verification run `49687990537` passed.
- Updated PR #9 title/body with scope, CI/release evidence and outstanding in-game validation. PR remains Open / Draft / not merged; head `5389fc43a61ba1e6eefa56014c8d8bebdbf7b5cb`.
- Do not claim solo continuation or item-quantity behavior is confirmed in-game until the user tests it. CI confirms only build and release packaging.



### 2026-12-16 09:11 Asia/Taipei — v0.0.51 Duty Support current-duty detection fix

- User reported with an attached screenshot that v0.0.50 blocked Start while they were already fighting Ultima Weapon with NPC party members in The Porta Decumana.
- The shown status was the “not verified solo run” branch (not the explicit multiplayer branch). v0.0.50 required current ContentFinderCondition ID 830 and one human party member; Duty Support may not populate the current ContentFinderCondition ID.
- Added a second exact duty signal: current TerritoryType ID 348 for Porta Decumana, while retaining the check that there is exactly one human party member. The ContentFinderCondition ID path remains supported. Other duties and parties with more than one human member are still blocked.
- Added an informational log with content ID, territory ID and human party-member count whenever an in-duty start is rejected, so a remaining false rejection can be diagnosed without guessing.
- Bumped project/manifest/UI/README/changelog/release workflow to v0.0.51.
- Build and package run `49689552022` succeeded. Release <https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.51>; ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.51/poetics-factory-latest.zip> (125,393 bytes; SHA-256 `4de071392b4b3c1970248fad77a2865bae64e9cd5f6f591681362ac4613e1b5e`).
- Updated GuildhestLooper `pluginmaster.json` in commit `991bff0dcf8430a1434caf968256cf225f018383`; all release links, version numbers and API 15 declarations were re-read. Verification run `49689887848` passed.
- Updated PR #9; it remains Open / Draft / not merged with head `162daf24b85719ff20b5a06a75a174e5b2a0959e`.
- The game behavior is still awaiting the user's retest of the same Duty Support run and a multiplayer-blocking check. Do not claim the fix has been confirmed in game yet.

### 2026-12-16 09:35 Asia/Taipei — v0.0.52 gear planner, solo continuation and AutoDuty bridge (staging)

- User reported that v0.0.51 still blocked Start while fighting The Ultima Weapon with NPCs. Reviewed the v0.0.51 branch: solo continuation required exactly one detected human party member. Duty Support can yield zero ContentId entries, so changed the check to accept zero or one human player while still requiring an in-duty state and the Porta Decumana ContentFinderCondition/TerritoryType signal. Multiplayer groups and other duties remain blocked. If recognition fails, the UI status now includes detected ContentFinderCondition ID, TerritoryType ID and human count.
- Added a Gear planner global clear that disables selected items across every saved job, level, slot and vendor profile. It does not change target quantities. Combat jobs are grouped by tank, healer, melee DPS, physical ranged DPS and magical ranged DPS.
- User chose a manual AutoDuty bridge: outside a duty and with the duty queue clear, pause the active AutoDuty loop, exchange checked missing Poetics gear, and keep AD paused until gear is equipped. When optional Stylist refresh is enabled and reports completed gearset updates, resume AD automatically; otherwise the UI provides a manual Resume AutoDuty button.
- Checked current AutoDuty source. Its public IPC includes IsLooping/Start/Stop state controls, and /ad pause and /ad resume commands are present; the current public API does not expose a Leveling mode getter/setter. The bridge therefore requires an in-app confirmation that AutoDuty is actively looping in Leveling mode, resets that confirmation at plugin load, and cannot independently verify the selected AD mode. User must choose Leveling inside AutoDuty first.
- Staging branch: staging/poetics-v0.0.52-gear-solo-autoduty; current source head after the build-workflow and configuration-migration updates: c541d57b14539a9e2fcdb326ca72e83e9e8fd5ec.
- Project, manifest, UI, README, changelog and build/release workflow are staged at v0.0.52. CI build/package/release validation has not run yet. Live validation of solo continuation, all-page clearing, AD pause/exchange/gearset/resume and purchase safety remains pending.

### 2026-12-16 09:43 Asia/Taipei — v0.0.52 build, release and manifest verification

- Final staging review found that clearing by Item ID could miss duplicate saved entries in different vendor profiles. Changed the global clear to disable every saved profile entry directly and save once if anything changed. Active branch head: c50f82f75bb063141e8171450875b4af50140f82.
- Build/package/release workflow run 49694845067 (run 493) succeeded on the final head, including .NET 10 build, manifest/DLL version check, package upload, tag move and GitHub Release upload.
- Testing release: https://github.com/sif941025/PoeticsFactory/releases/tag/poetics-v0.0.52. ZIP: https://github.com/sif941025/PoeticsFactory/releases/download/poetics-v0.0.52/poetics-factory-latest.zip (128,245 bytes; SHA-256 7d36afee655b002f8aa7d4491f397bde7d0d94427311ce1fd44b9c50558f53bf).
- GuildhestLooper pluginmaster.json now points Install / Update / Testing to the v0.0.52 package, assembly versions and testing channel are 0.0.52.0. Timestamp refresh commit 46852b8d27c04d57232d1a3746fa2d583b0b99f9; mirror verification run 49695083747 (run 86) succeeded.
- Updated PR #9 to head c50f82f75bb063141e8171450875b4af50140f82; it remains Open / Draft / not merged. CI confirms build and packaging only. The user's live tests of solo NPC continuation, global clear, gear purchases, AutoDuty Leveling pause/exchange/resume and gearset refresh are still pending.
