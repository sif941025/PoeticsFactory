# AI_LOG — Poetics Factory 專案持續交接紀錄

> **這份檔案是 Poetics Factory 的長期 AI 開發交接紀錄（Source of Truth for AI Handoff）。**
> 新對話接手本專案時，必須先讀完本檔，再檢查 GitHub 上的最新分支、Commit、PR、CI 與 Release；不可只依賴聊天摘要。
>
> Canonical path: `main/AI_LOG.md`
> Last updated: **2026-12-20 (Asia/Taipei)**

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
| v0.0.42 source code | Implemented | Dispatches a complete, unmodified copy of the registered AtkEvent; logs event-chain details |
| Purchase confirmation after target changes | Implemented | Purchase queue remains bound to captured vendor profile; no per-tick NPC Target requirement after request |
| Multi-item purchase after shop close | Implemented | Reopens the same vendor's exchange for the next missing queued item |
| Developer Tools status | Clarified | Global checked-gear test uses Automatic Purchase; Developer Purchase status is only for single-item tests |
| .NET 10 / Dalamud API 15 build | Passed | Push run 49526361647 and PR run 49526375211 on SHA c063564… |
| Plugin package / ZIP | Passed | Release v0.0.42, asset 129,187 bytes |
| GuildhestLooper pluginmaster | Updated | PoeticsFactory 0.0.42.0; manifest commit e81ea37… |
| PR #3 | Open / Draft | Head c063564…; not merged |
| Five vendor catalog | Implemented | Full in-game routes still need verification |
| Currency Exchange dual AtkValue layouts | Implemented in v0.0.38 | Reads standard 1066/456/1310 and shifted -2 1064/454/1308 |
| SelectYesno confirmation identity/cost validation | Implemented | Item ID/name/currency/total price still checked before Yes; full AtkEvent preserved |
| Developer one-item purchase | Pending v0.0.42 in-game test | User's manual Yes click succeeds while plugin click fails; test unmodified AtkEvent path |
| Accessories single-item purchase | Pending in-game test | Verify page updates, prompt appears, purchase completes |
| All-vendor cross-series purchase | Pending in-game test | Verify same-vendor reopen and cross-vendor continuation |
| Threshold-triggered farm → exchange | Pending in-game test | Test after single-item purchase paths pass |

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


### 2026-12-15 — v0.0.45 native shop crash isolation

- Reviewed the user's uploaded crash pack `crash-20261215202655(1).tspack`. The log shows vendor travel and NPC interaction at Auriana completed; the plugin then opened the Poetics vendor menu, selected the DoM option, and parsed 10 Currency Exchange offers.
- The selected target was Accessories item ID `8919` (Augmented Ironworks Earrings of Healing). The crash occurred immediately after the plugin attempted to dispatch the Accessories radio-button event on Currency Exchange node 10.
- Native crash: `C0000005` in `AddonShopExchangeCurrency.ReceiveEvent+0x571`. Managed stack: `InclusionShopReader.TryClickNativeButton` → `TrySelectCurrencyExchangeItemPage` → `VendorShopOpener.Tick` → `ExchangeProfileManager.TickVendorShopOpener` → `Plugin.DrawUI`.
- This establishes that the observed failure is after NPC interaction, during Currency Exchange page switching; it is not evidence of a navigation or NPC interaction failure.
- Additional runtime issue identified: the v0.0.44 `Plugin.DrawUI()` callback performs all game-state polling and automation ticks, including native addon event dispatch, from `UiBuilder.Draw`. That callback should only render plugin windows.
- v0.0.45 mitigation on branch `test/v0.0.45-framework-update`: injected `IFramework`, moved dependency refresh, Poetics/inventory/shop reads, vendor travel, shop opening, native tab selection, purchase/verification ticks, Stylist, vnavmesh and duty automation to `IFramework.Update`; `UiBuilder.Draw` now only calls `windowSystem.Draw()`. The existing purchase validations and native click helper remain unchanged for this isolation test.
- Updated project/manifest version to `0.0.45.0`, README and CHANGELOG. The build workflow is configured to build and publish only the separate v0.0.45 test branch; v0.0.44 release files are not overwritten.
- Important uncertainty: the crash stack proves the unsafe call path was entered from `UiBuilder.Draw`, but it does not by itself prove draw-phase reentrancy was the sole cause of the native access violation. If v0.0.45 still crashes on the same tab event while running in `IFramework.Update`, the next investigation must focus on the exact `AtkEventData`/listener payload expected by `AddonShopExchangeCurrency.ReceiveEvent`, or replace this tab interaction with a supported addon callback. Do not claim the client crash is fixed based on compilation alone.
- Live client validation remains required: open Auriana's exchange, select one Accessories target, confirm the tab switches without a crash, then validate the item confirmation, exact Poetics deduction and inventory increment.


### 2026-12-15 — v0.0.46 restore the native event contract removed in v0.0.44

- Reviewed the user's second crash pack `crash-20261215204113.tspack`. The plugin log confirms that v0.0.45 loaded at 20:40:59, began the same Auriana route, interacted with the NPC, selected DoM, read 10 live offers, and then crashed at Accessories node 10.
- New stack: `C0000005` in `AddonShopExchangeCurrency.ReceiveEvent+0x571`; call chain is `TryClickNativeButton` → `TrySelectCurrencyExchangeItemPage` → `VendorShopOpener.Tick` → `ExchangeProfileManager.TickVendorShopOpener` → `Plugin.OnFrameworkUpdate`. The change from Draw to Framework.Update did not fix the crash.
- Diffed the original v0.0.42 dispatcher against v0.0.44. v0.0.42 validated the addon ReceiveEvent vtable, traversed the registered event chain, selected only a unique non-global ButtonClick owned by that addon, copied the full AtkEvent, created `AtkEventData eventData = default`, and called `selectedEvent->Listener->ReceiveEvent(..., &click, &eventData)`.
- v0.0.44 replaced this with a direct `addon->ReceiveEvent(..., clickEvent)` call and removed the event-listener ownership/filtering plus the explicit AtkEventData argument. That was not dead code: the generated native signature includes an `AtkEventData*` argument. The null/omitted event-data argument is consistent with the identical native access violation observed in both crash packs.
- User correctly challenged whether the v0.0.44 cleanup removed something necessary. Confirmed regression: the native event dispatcher lost a required argument and safety checks.
- v0.0.46 on branch `test/v0.0.46-eventdata-restore`: restored the v0.0.42 dispatcher logic while retaining v0.0.45's IFramework.Update placement and loaded-addon guard. It now passes a valid initialized AtkEventData pointer to the event listener and rejects ambiguous, unrelated, global or malformed event registrations.
- Version, manifest, README, changelog, workflow and AI log are being updated to 0.0.46. Preserve v0.0.44/v0.0.45 releases; do not overwrite them.
- Build/CI success cannot establish that the crash is fixed. First live test: one Accessories item at Auriana; verify node 10 switches without crashing. Only after that test a native confirmation, Poetics deduction and inventory increment.


### 2026-12-16 — v0.0.53 Automatic Leveling first implementation

- Created development branch `feature/automatic-leveling-v0.0.53-work` from the current v0.0.52 staging head. An earlier branch name was accidentally created from the v0.0.42 merge-base; that stale branch is not used. All v0.0.53 implementation work is on the `-work` branch.
- Added persisted opt-in Automatic Leveling settings and last-completed milestone state.
- Added active-job / character-level monitoring for the 50/60/70/80/90 Poetics gear tiers.
- Added level-specific gear-plan checks and an optional gear-level filter to the production multi-vendor workflow, so the automation does not purchase checked items from unrelated tiers.
- Added AutoDuty pause request at a newly reached milestone; the state machine waits for the current duty and queue to clear before starting the corresponding gear exchange.
- Reuses existing transaction validation and multi-vendor workflow. Failed or insufficient-currency exchanges remain paused; successful exchanges follow the existing Stylist/manual-resume path.
- Added UI setup instructions: select desired items for each gear level in advance, and ensure the selected Gear planner job matches the active combat job.
- Important limitation: automatic farming for a Poetics shortfall is not implemented in this first slice. The plugin safely stops and reports a failed exchange rather than silently buying partial or wrong-tier gear.
- Updated project/manifest to 0.0.53. Added the development branch to CI artifact builds only; release/tag steps intentionally remain restricted to the existing release branches.
- CI and in-game validation are pending. Do not publish a release or claim live functionality until the build passes and the state machine is tested in FFXIV.


- Follow-up hardening: the active job abbreviation is now used to build an allowed Item ID set, and that set filters both vendor routing and the actual automatic-purchase queue. This prevents checked gear for a different job at the same milestone from being bought.
- Follow-up safety: disabling the feature while an AutoDuty pause is already pending no longer abandons the pending exchange state machine.
- CI run `49759122288` was created for PR validation on commit `16ce7f10212dfca7d9f1b990f9f1735620ee25d7`; it was still `in_progress` at last inspection, with .NET setup pending. Later source changes advanced the branch to `8973fc2eb09bb52ae3d7655e0aacb3f3b6ec5da6`; those latest changes have not yet been confirmed by a completed CI run.


- Final review found that vendor-level filtering alone was insufficient because the shared automatic purchase queue still included every checked item in the vendor profile. Fixed this by carrying the allowed active-job Item ID set through the workflow and filtering the actual purchase queue and per-vendor continuation.
- Latest source/documentation head at this checkpoint: `a7cd05eb62f94423d17d04ef2ceea998b1e00c1a`.
- PR #11 targets `staging/poetics-v0.0.52-gear-solo-autoduty` and is open as a draft. CI runs `49759122288` and `49759298776` were both cancelled before build steps completed; there is no successful compile/package result yet. Do not describe this branch as build-verified or release-ready.



### 2026-12-16 — v0.0.55 Intelligent Leveling implementation (PR #13)

- Created feature branch `feature/intelligent-leveling-duty-ilvl-controller` from `fix/vendor-navigation-and-multi-purchase-v0.0.54`, keeping the earlier vendor/purchase bug-fix PR #12 separate. Draft PR #13 targets the v0.0.54 fix branch: https://github.com/sif941025/PoeticsFactory/pull/13.
- Replaced the previous character-level 50/60/70/80/90 checklist model with a duty-driven controller. Character Level, item Equip Level, individual Item Level, actual Average Item Level and the duty's required job level / item level are separate values.
- Added `LevelingDutyRequirementCatalog` based on AutoDuty's LevelingHelper duty list and the two level 50-61 route variants. It checks loaded SkipCutscene or Skippy's MSQ Roulette setting to follow AutoDuty's route. The route state is rechecked every 10 seconds so plugin profile changes do not permanently leave a stale route cached.
- Added a minimal gear-upgrade planner using the active job's Poetics gear candidates and currently equipped slot item levels. It rebuilds the same weighted 12-slot item-level total used by AutoDuty's InventoryHelper (including the extra main-hand weight if no offhand is equipped) and refuses to plan if its calculated average does not exactly match the game's live `UIState.CurrentItemLevel`. It chooses the largest per-slot gains first to minimize the number of pieces, then rechecks the real game average after equipping.
- Added per-run purchase target quantities that do not change the saved Gear tab enabled checkboxes or target quantities. The existing multi-vendor exchange and inventory delivery verification are reused. Planned items are automatically moved from inventory / Armoury Chest into their corresponding equipped slots, and the current gearset is refreshed.
- The controller pauses AutoDuty only when the highest level-eligible leveling duty's minimum item level exceeds the live average. It waits for the active duty and queue to clear, exchanges only the planned pieces, equips them, and resumes AutoDuty only after the game's actual average iLvl meets the requirement. If the newly equipped average is still too low, it replans.
- If the exchange detects an actual currency shortfall, it uses the configured existing Poetics farming mode for The Porta Decumana (Lv.50) until the shortfall (plus reserve) is covered, then retries the exchange. During this farm, it stops between duties at the configurable lowest-durability threshold (default 50%) and invokes AutoDuty's `/ad repair` active-helper command; farming resumes only after equipped durability reaches at least 99%.
- AutoDuty's selected Leveling mode still requires explicit user confirmation in Poetics Factory because AutoDuty's public IPC does not provide a getter for the active Leveling mode. Poetics Factory does not switch the user's AutoDuty mode.
- Updated the Intelligent Leveling UI, configuration schema to version 10, project/assembly/manifest version to 0.0.55, README and CHANGELOG. The CI workflow runs for PR #13 and uploads a test package artifact, but skips publishing tags/releases on pull requests.
- Initial full build/package verification succeeded on `b8ddbbde825632c18520362fd1f90dc2f0fda4fb` (run `49777812368`). After the route-cache, exact weighted iLvl calculation and currency-shortfall reset changes, follow-up CI run `49779164733` succeeded on the current feature head `ac20810eb000d9af2742e3d8d90f67be8980ef22`. The run completed .NET restore/build, package verification and Actions artifact upload; artifact `16989096768` is `PoeticsFactory-v0.0.55`.
- No in-game validation has been performed. The game-side pause timing, shop interaction, item equip movement, repair helper transitions and final AutoDuty resume must be tested in FFXIV before merging or publishing a testing-channel release.


### 2026-12-17 — v0.0.57 Intelligent Leveling automation deadlock and target-queue fix

- Investigated the user's live report: both AutoDuty confirmation and Intelligent Leveling were enabled; AutoDuty stopped, but Poetics Factory did not exchange/equip the level-appropriate gear.
- Found a purchase-queue inconsistency in ExchangeProfileManager: queue creation allowed temporary Intelligent Leveling target IDs, but three later lookups (verified delivery, shop reopen and next-item selection) required entry.Enabled. Automatically planned items are intentionally saved with Enabled = false so they do not pollute the manual Gear planner, so these lookups silently skipped them. Added one shared IsAutomaticPurchaseTarget predicate and used it consistently across queue construction, workflow vendor selection and all purchase-tick lookups.
- Found a second, more serious pause-ordering deadlock. AutoDuty's /ad pause changes its route stage to Paused immediately; the AutoDuty implementation skips its normal duty-exit handling while the stage is Paused. The previous Intelligent Leveling code paused AutoDuty as soon as it detected insufficient iLvl, potentially mid-duty, then waited for the duty and queue to clear. That prevented AutoDuty from naturally finishing/exiting the duty and could leave the workflow stuck indefinitely.
- Corrected the state machine: initial detection only records a pending gear plan. It allows the current AutoDuty duty to finish and waits until the player is outside the duty, area transition is complete and Duty Finder queue state is None. Only then does it re-read the latest combat job level and actual equipped average iLvl, choose the current highest level-eligible AutoDuty duty, rebuild the minimal gear upgrade plan and issue /ad pause in the safe between-duty window.
- If leveling during the finishing duty already makes the current iLvl sufficient, or the active job/duty/Poetics plan is unsupported, it cancels the pending exchange and leaves AutoDuty running. If AutoDuty was manually stopped before the safe pause point, it does not claim to own or resume that stopped loop.
- Preserved the complete sequence after safe pause: temporary target set → verified multi-vendor Poetics purchases → automatic equip per slot → verify live slot and actual average iLvl → /ad resume only after the duty requirement is satisfied. If currency is insufficient, the existing The Porta Decumana farming and AutoDuty /ad repair fallback remains active while AutoDuty is paused.
- Updated version/manifest/changelog/README/workflow to v0.0.57. v0.0.56 remains a prior test release; v0.0.52 stable channel is not changed.
- AutoDuty pause behavior was checked against its current source implementation (Stage.Paused and the CheckFinishing gate): /ad pause is an immediate route pause, not a queue-to-finish request. This is why waiting until a safe between-duty point is required.
- Windows build/package CI succeeded on commit `2ae32ef51ab3323538998b8d9a93b71d52fe697c` (run `50013208179`): .NET restore/build, package verification, artifact upload, testing tag move and v0.0.57 GitHub Release all passed. Release asset: `https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.57/poetics-factory-latest.zip` (148,266 bytes).
- Updated `GuildhestLooper/pluginmaster.json` on commit `34903dc1b1699d413b8e7de1cae003d79f4ec9c6`: TestingAssemblyVersion `0.0.57.0` and DownloadLinkTesting now target the v0.0.57 release; stable AssemblyVersion `0.0.52.0` and stable download URLs remain unchanged. Custom-repository mirror validation passed in GuildhestLooper workflow run `50013425239`.
- Build and metadata verification are complete. Actual live in-game vendor travel, item purchase, equip confirmation and AutoDuty resume behavior remain unverified until tested by the user in FFXIV.


### 2026-12-17 — v0.0.58 Intelligent Leveling planner diagnostics

- Investigated the screenshot showing The Qitana Ravel requirement iLvl 380, current game average iLvl 369 and the generic no-supported-upgrade message. The planner needs a total weighted increase of `12 × (380 - 369) = 132` iLvl points across the game's 12 weighted equipment slots. Finding a vendor item alone does not establish that the set of currently inferior slots can close this total gap.
- Confirmed public item data: Augmented Scaevan accessories (e.g., the choker/bracelet/ring) are equip level 70 and item level 400; The Qitana Ravel's minimum average item level is 380. A conditional illustration: replacing three iLvl 390 accessories with iLvl 400 items adds only 30 weighted points, moving 369 to about 371, not 380. User's exact equipped accessory iLvls are not visible in the screenshot, so this is an example, not a claim about their current pieces.
- Removed the 100-item UI picker cap from the Intelligent Leveling scan by adding `GameDataCatalog.SearchAllEquipmentItems`; the interactive Gear item picker remains capped for UI responsiveness.
- Added `ExchangeProfileManager.GearPlanDiagnostic`. When no full plan can reach the duty threshold, status/log now reports candidate count, upgradeable slot count, current→target item level per slot, total possible weighted gain, required weighted gain, theoretical maximum average item level and slots without an upgrade. It also distinguishes unavailable/unloaded inventory and mismatch between slot-reconstructed average and the game's live average.
- Replaced generic no-plan text in initial detection, safe between-duty re-evaluation and post-equip replan failure with the diagnostic. This should establish whether the user's three accessories are recognised but insufficient, or whether the current job/slot filters still exclude them.
- Updated project/manifest/plugin header/workflow/README/CHANGELOG to v0.0.58. v0.0.57 stays available as a previous testing release; stable v0.0.52 is untouched.
- The first v0.0.58 CI attempt (`50032292448`) caught one compile-time property-name typo in the new diagnostic formatter (`SheetSlot` instead of `SheetSlotName`); corrected it in commit `dc868e3c7c728ae127bb97219c634b9aba8be98a`.
- Windows build/package CI then passed on commit `dc868e3c7c728ae127bb97219c634b9aba8be98a` (run `50032691052`): restore/build, package verification, test artifact upload, testing tag move and v0.0.58 Release asset upload succeeded. Asset: `https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.58/poetics-factory-latest.zip` (150,063 bytes).
- Updated `GuildhestLooper/pluginmaster.json` on commit `bee48800caa6c277560fcf987883bf54d0959458`: TestingAssemblyVersion `0.0.58.0` and DownloadLinkTesting point to the v0.0.58 package; stable `0.0.52.0` URLs remain unchanged. Custom pluginmaster verification has been triggered; live character-specific candidate output and vendor/equip behavior still require FFXIV validation.


### 2026-12-17 — v0.0.59 native equipped-slot mapping fix

- User's v0.0.58 screenshot showed a persistent baseline mismatch: planner calculated 392 while the live game/AutoDuty value was 369, even though the candidate scan found 10 supported Poetics items. The safety check correctly prevented purchases; the equipped slot reconstruction was the problem.
- Compared FFXIVClientStructs `RaptureGearsetModule.GearsetItemIndex`: MainHand=0, OffHand=1, Head=2, Body=3, Hands=4, removed Belt=5, Legs=6, Feet=7, Ears=8, Neck=9, Wrists=10, RingRight=11, RingLeft=12, SoulStone=13. The existing planner omitted belt/soulstone correctly, but assumed the `InventoryContainer.Items` array index was identical to every gearset slot enum value.
- The `InventoryItem` struct exposes `Slot` as its native equipped slot, and `GetItemId()` resolves item IDs with item flags. AutoDuty's inventory scan also enumerates equipped items and reads the `Slot` field to distinguish main-hand and offhand, rather than using the array index as a slot identity.
- Replaced array-index mapping with a dictionary built by enumerating EquippedItems and keying each non-empty item by `InventoryItem.Slot`; symbolic entries are followed through `GetLinkedItem()` (up to four links), then the resolved item is read through `GetItemId()` so flags are applied before normalization and Excel Item lookup. Offhand detection and all per-slot reads now use this native mapping.
- Kept the 12 weighted active equipment slots, excluding removed belt and soul crystal. Main hand receives weight 2 only when the native OffHand slot is empty. Mismatch diagnostic now includes weighted total and per-slot item ID/iLvl/weight for verification.
- Updated version/project/manifest/docs/Workflow to v0.0.59. Prior v0.0.58 candidate-untruncated diagnostics and v0.0.57 purchase-target/safe AutoDuty-pause fixes are retained. v0.0.52 stable channel is untouched.
- The native-slot implementation passed Windows restore/build, package verification, test artifact upload, testing tag move and Release upload on commit `51760de9aa332285bc7488b36a574114c2e2e130` (run `50034484759`). After adding explicit symbolic-link resolution and clarifying its documentation, the latest commit `4607925842d5d03f3176c5ee125bed9c3875daeb` also passed the full Windows build/package/release workflow (run `50034866685`). Latest test ZIP is `https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.59/poetics-factory-latest.zip` (150,880 bytes).
- Updated `GuildhestLooper/pluginmaster.json` on commit `d812bc70554c321e522c667af1c4545adcb4f0db`: TestingAssemblyVersion `0.0.59.0` and DownloadLinkTesting target the v0.0.59 release; custom repository mirror validation passed in run `50034663512`. Stable version remains `0.0.52.0` and stable URLs are unchanged.
- Build/package and pluginmaster validation are complete. The user's live game must now confirm whether native-slot reconstruction equals the game-reported 369 and whether the per-slot diagnostics show correct equipped item IDs/iLvls. Do not claim the original 392-vs-369 mismatch is fixed in the user's client until that screenshot is received.


### 2026-12-17 — v0.0.60 incremental next-duty Poetics gear loop

- User clarified the intended operating case: the character is outside a duty, AutoDuty Leveling is running but cannot enter the upcoming duty because the live average iLvl is too low. Poetics Factory must immediately take over at that point; the earlier finish-current-duty rule applies only when actually bound by an active duty.
- Target the next leveling duty unlocked at current combat job level + 1, not merely the highest duty eligible at the current level. This prepares a level 60 job for the level 61 duty with level 60 Shire gear, and analogously level 70→71 (Scaevan), 80→81 (Cryptlurker), 90→91 (Credendum).
- Replace the all-at-once minimum set calculation with a single-step incremental planner. It identifies the strongest improvement for the weakest supported equipped slot, returns one GearUpgradeStep, purchases and equips it, then the existing verification phase reads the live average and re-runs the planner. Continue until average meets the next duty gate or no supported slot can improve.
- Root cause of 392 vs 369: item ID 52439 is Halone's Earring. Its Item page says item level and attributes vary by job/current character level, but its static Item sheet value is 690. Summing that static value as though it were a normal iLvl 690 accessory inflated the simulated average. Treat it as level-scaled for slot comparison and stop reconstructing the total average from static Item sheet values. The live UIState.CurrentItemLevel remains the single authority for overall average.
- Preserve the native equipped-slot mapping and symbolic item link resolution for identifying which item is in each slot. Do not make aggregate plan eligibility depend on a static slot-level sum.
- Keep Poetics shortfall per single planned item: farm The Porta Decumana until the next piece is affordable, then exchange/equip and continue the loop. Once live average meets the next-duty requirement, resume AutoDuty Leveling.
- AutoDuty handoff: when already inside a duty, let it finish and wait for area transition/queue to clear; when outside a duty with no active queue and next-duty iLvl gate unsatisfied, pause immediately and start the next-piece workflow.
- Updated target lookup to characterLevel + 1 and allowed level 100 in the catalog lookup. v0.0.52 stable channel remains unchanged. New build and pluginmaster validation pending; no live result is claimed until the user tests it.


### 2026-12-17 — v0.0.61 equipped-item verification and Armoury scan fix

- User reported `Waiting for planned item 35779 to appear in inventory. Item 35779 is not present in the inventory or Armoury Chest yet.` Item 35779 is Augmented Scaevan Magitek Wings, a Sage main-hand weapon (equip Lv.70, iLvl 400, Poetics cost 600).
- Traced the equip code. `IsGearUpgradeEquipped` used `equipped->Items[TargetGearsetSlotIndex]`, the same invalid assumption about direct container array indexing that had already been removed from planner average reconstruction. If MoveItemSlot had already transferred the item into EquippedItems but the array-index check missed it, the source scan excluded EquippedItems and returned a misleading "not present" message.
- Replaced equipped-state verification with `InventoryManager.GetInventorySlot(InventoryType.EquippedItems, targetSlot)`, which is the native accessor intended for a specific gearset slot. Resolve symbolic inventory references and item flags before comparing item IDs.
- Updated source scan to use `InventoryContainer.GetInventorySlot` and the same symbolic-link resolver. Added `InventoryType.ArmoryRings` to support ring replacement; FFXIV stores both rings in one combined Armoury container, not separate left/right containers.
- Log the MoveItemSlot return code. If no source entry is found, cross-check `GetInventoryItemCount` (checkEquipped + checkArmory) and report whether the game sees a copy but the slot scan misses it or the item was not actually delivered.
- User also clarified that level-scaling EXP bonus equipment (in current character context, Halone's Earring Item 52439) is to be retained as adaptive leveling gear. The existing v0.0.60 planner already caps its comparison level by character tier instead of treating its static Item sheet level 690 as real, so it remains non-replaceable by same-tier Poetics earrings; preserve that behavior.
- Updated project/manifest/workflow/docs to v0.0.61. v0.0.52 stable channel remains untouched. Windows .NET 10 build/package/release succeeded on commit `055d2e5049b1e03bfde426052e06073b18bff7df` (run `50043234181`). The v0.0.61 test ZIP (`150,949` bytes) is published at `https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.61/poetics-factory-latest.zip`. Custom pluginmaster mirror verification also passed in GuildhestLooper run `50043588252`; pluginmaster TestingAssemblyVersion is `0.0.61.0`, while stable `0.0.52.0` and its URL remain unchanged.
- The new code still needs in-game confirmation that the earlier item 35779 false-not-found state is resolved; no live purchase/equip result is claimed yet.


### 2026-12-17 — v0.0.62 reliable AutoDuty queue handoff

- User reported AutoDuty still continuing the next duty loop even though Poetics Factory attempted to pause it before gear purchase.
- Compared AutoDuty's current source. `/ad pause` sets `Stage = Paused`, stops VNav path movement, and sets TaskManager step mode. However the AutoDuty `QueueHelper` is an `ActiveHelperBase<T>` subscribed independently to `Svc.Framework.Update`; its `HelperUpdate` does not gate on `Stage.Paused`. Therefore an already-running Duty Finder / Duty Support helper can continue queue registration while the route is paused. This is the root cause of the observed failure.
- Replaced Intelligent Leveling's pause dispatch with `/ad stop` at the safe outside-duty point. AutoDuty's `StopAndResetALL` sets `States = None`, aborts TaskManager, and iterates all active helpers calling `StopIfRunning()`, which stops QueueHelper as well as the route. This is intentionally a controlled stop/restart handoff, not a route-only pause.
- Added StoppingAutoDuty phase. Confirm `AutoDuty.IsStopped` and `!AutoDuty.IsLooping`; for any remaining Pending/Queued/Ready/Accepted queue state call `ContentsFinder.CancelQueue()` and wait for None. Do not start vendor navigation until stop and queue withdrawal are confirmed.
- Added race guard: if a queued duty enters while AutoDuty is stopping, restart AutoDuty in the current territory using public `AutoDuty.Run` and return to WaitingForDutyExit so the duty can complete normally before another handoff.
- After a verified gear upgrade reaches the target average, start the next level-eligible territory through public `AutoDuty.Run(territoryType, 0, false)` and verify `AutoDuty.IsLooping == true`. The AutoDuty StopAndReset source does not reset its selected `LevelingModeEnum`, so its user's Support/Trust Leveling choice remains in memory. The run call retains existing DutyMode and loop count (`loops=0` leaves configured LoopTimes unchanged), while setting the current next-duty territory based on current job level + 1.
- Manual Resume button after an Intelligent Leveling failure now uses the same Run IPC restart rather than `/ad resume`, because `/ad resume` only acts when Stage is Paused and is ineffective after the full Stop command.
- Stable channel v0.0.52 remains untouched. v0.0.62 Windows build/package and pluginmaster mirror validation pending; in-game verification required.


### 2026-12-17 — v0.0.62 final AutoDuty handoff hardening and CI corrections

- Initial v0.0.62 build run `50046936353` failed on three compile diagnostics: two C# definite-assignment errors for `restartMessage` because of short-circuit `||`, and one IPC type signature error because `GetIpcSubscriber<uint,int,bool>` describes two arguments with a bool return rather than three void arguments.
- Fixed both short-circuit sites by initializing `restartMessage` before the condition. Correct three-argument void IPC subscriber to `GetIpcSubscriber<uint,int,bool,object>` so `InvokeAction(territoryTypeId, 0, false)` maps to AutoDuty IPCProvider.Run(uint,int,bool).
- Verified current AutoDuty IPCProvider exports `[EzIPC] void Stop()`, `[EzIPC] void Run(uint territoryType,int loops=0,bool bareMode=false)`, `IsStopped()` and `IsLooping()`. Changed stop dispatch from chat command parsing to direct `AutoDuty.Stop` IPC (`GetIpcSubscriber<object>`, `HasAction`, `InvokeAction`).
- Verified AutoDuty Stage.Stopped calls StopAndResetALL, which sets States=None, aborts TaskManager, stops VNav path and iterates all ActiveHelpers calling StopIfRunning. QueueHelper is an independent Framework.Update ActiveHelper, so this full stop is required; `/ad pause` only pauses the route and does not stop QueueHelper.
- Verified `AutoDuty.Run` IPC signature in AutoDuty IPCProvider is three arguments `(uint territoryType, int loops=0, bool bareMode=false)`; public Run delegates to `Plugin.Run(... startFromZero:true, bareMode:...)`. `StopAndResetALL` does not reset the selected LevelingModeEnum, so restarting using current+1 territory retains the user's Support/Trust Leveling choice.
- Verified FFXIVClientStructs `ContentsFinder.QueueInfo` exposes `CancelQueue()` (send queue-withdraw packet). Changed call to `contentsFinder->QueueInfo.CancelQueue()` and added a two-second retry throttle plus 15-second timeout so it does not send a cancel packet every Framework.Update frame or hang forever.
- Final implementation: safe outside-duty handoff → AutoDuty.Stop IPC → confirm IsStopped=true and IsLooping=false → cancel/await outstanding queue withdrawal → start vendor exchange. Queue-pop race restarts current territory and lets duty complete. After gear threshold, AutoDuty.Run next level territory and verify looping=true. Any IPC failure leaves AutoDuty stopped and displays explicit recoverable status.
- Current validation pending on latest commit. Do not claim this works in-game until user test confirms AutoDuty's next duty no longer queues during vendor exchange and resumes afterward.


### 2026-12-17 — v0.0.63 manual AutoDuty handoff and adaptive gear protection

- Found a remaining route in the manual AutoDuty gear-exchange bridge that still sent `/ad pause` and immediately started the vendor workflow. This was not protected by the v0.0.62 Intelligent Leveling full-stop fix.
- Replaced the manual bridge with the same controlled handoff: determine the next level-eligible duty, invoke public `AutoDuty.Stop`, wait for `IsStopped=true` and `IsLooping=false`, withdraw any race-created Duty Finder queue at a two-second throttle, and start the vendor workflow only after queue state is None.
- Added a duty-pop race guard. If a duty begins while the stop is being confirmed, the exchange is abandoned and AutoDuty is restarted for the current territory; no vendor/equipment operation runs inside the duty.
- Made manual recovery idempotent: before issuing `AutoDuty.Run`, check whether AutoDuty is already looping so a delayed stop acknowledgement cannot create a duplicate route.
- Added explicit protection for adaptive EXP leveling gear Item 52439: the automatic planner never selects the protected equipped slot, protected item ID cannot be used as a planned equip target, and the equip routine refuses to displace that item from its slot.
- Updated development version, manifest and testing workflow to v0.0.63. Stable v0.0.52 remains unchanged.
- CI build/package result for the final history-preserving commit is pending. Live FFXIV testing is still required to verify actual AD queue shutdown, exchange and restart behavior.


### 2026-12-17 — v0.0.64 restore AutoDuty's own automatic Support/Trust Leveling

- User clarified the intended behavior: AutoDuty owns the leveling strategy. Support/Duty Support is the base leveling mode before the Trust threshold; after level 70, AutoDuty's own `PreferTrustOverSupportLeveling` option selects Trust Solo when the Trust roster can run the same highest relevant duty, otherwise AutoDuty falls back to Support. Poetics Factory must not expose three manual party-mode choices or implement its own level switch.
- Verified current public AutoDuty IPC source: `GetConfig(string)`, `SetConfig(string, object)`, `Run(uint territoryType, int loops=0, bool bareMode=false)`, `Stop()`, `IsStopped()`, `IsLooping()`, `ContentHasPath(uint)`, and `SetLevelingMode(int)`. AutoDuty's special `SetConfig("leveling", "Support")` handler synchronizes DutyMode.Support and Plugin.LevelingModeEnum.Support. The profile setting is readable as `Meta.PreferTrustOverSupportLeveling`.
- Critical call order: the public AutoDuty.Run IPC first sets AutoDutyModeEnum=Looping; that setter clears LevelingModeEnum and CurrentTerritoryContent. Therefore do NOT call SetConfig("leveling","Support") before Run. Bootstrap Run with a valid current-level eligible territory, then immediately call SetConfig("leveling","Support") so the base Leveling state is restored before AutoDuty advances its loop. Its built-in LoopTasks subsequently performs the Support→Trust selection.
- Added a preflight before either manual or Intelligent Leveling stops AutoDuty. Require Stop, Run, SetConfig, GetConfig, IsStopped, IsLooping and ContentHasPath; require AutoDuty's AutoDutyModeEnum=Looping; verify the Trust preference. If PreferTrustOverSupportLeveling is false, enable it through AutoDuty.SetConfig and read it back before stopping. If any required IPC is missing, leave AutoDuty running and do not start a handoff.
- Reworked the single resume helper for manual and Intelligent Leveling flows. It chooses the current-level eligible duty as a bootstrap (or current territory if a duty entered during the Stop race), verifies ContentHasPath, invokes Run(bootstrap, 0, false) only when not already looping, then invokes SetConfig("leveling","Support"). It verifies active loop, stopped state, base DutyMode.Support and the Trust preference readback. AutoDuty remains responsible for subsequent duty and Trust/Solo selection.
- Preserve v0.0.63 manual Stop/queue withdrawal race handling and Item 52439 adaptive gear protection. No separate manual Support/Trust mode selector was added.
- Windows .NET 10 build, package verification, testing ZIP upload, testing tag move and GitHub Release all passed on final code commit `0f032d4997abb0f83cfbe5bed510fbca896dac6a` (workflow run `50054599466`). Final test ZIP is `https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.64/poetics-factory-latest.zip` (156,390 bytes). Testing manifest updated on GuildhestLooper commit `bf122e67513119e512357b72cc86d1386e6d0a75`; mirror verification run `50054935920` was still in progress at this note. Stable v0.0.52 unchanged. Live FFXIV client validation is still required; AutoDuty does not expose a getter for internal LevelingModeEnum, so status only claims the SetConfig request and available public-state readbacks, not a direct readback of that private mode.


- Final review follow-up: manual Resume must not skip Leveling restoration when AutoDuty is already looping (for example, after a user manually restarted it). The common recovery helper now checks current state and sends only SetConfig(leveling=Support) when a loop is already active, avoiding a duplicate Run call while still restoring the automatic Leveling mode.
- README now documents v0.0.64's AutoDuty-owned Support/Trust recovery instead of implying that the old Support/Trust selection simply survives Run.


### 2026-12-17 — v0.0.65 locate planned gear in EquippedItems

- User screenshot showed the game counter reporting 1 copy of planned Item 35779 while Poetics Factory could not find it in 15 loaded Inventory/Armoury containers. This is consistent with the inventory counter's `checkEquipped: true` flag counting EquippedItems while `TryEquipGearUpgrade` only scanned Inventory1–4 and the 11 Armoury containers.
- Added an explicit EquippedItems scan using each `InventoryItem.Slot` as the native gear slot. The same native-slot lookup now backs `IsGearUpgradeEquipped` and the protected-target-slot guard, rather than relying only on a separate accessor interpretation.
- If the planned item is already equipped in its target native slot, mark the step complete without attempting a move. If it is equipped in another slot, keep it out of the source-container move path and report the exact native slot(s); do not move a worn item as if it were in inventory.
- After symbolic-link resolution, fall back to raw `InventoryItem.ItemId` if `GetItemId()` returns zero. Keep normalization for HQ IDs.
- Expanded mismatch diagnostics to show equipped matches and the number of non-equipped copies implied by the game counter but not located in the bag/Armoury scan.
- Bumped testing package to v0.0.65. Stable v0.0.52 unchanged. Build/package CI and live inventory test pending.


### 2026-12-17 — v0.0.66 connect AutoDuty natural Leveling stop to Poetics gear preparation

- User clarified that Poetics Factory's own farming works; the broken integration is specifically the transition from AutoDuty Leveling ending to automatic Poetics gear preparation.
- Root cause: `UpdateAutomaticLeveling` and `PauseAutoDutyAtSafeExchangePoint` both required `AutoDuty.IsLooping=true`. Once AutoDuty completes its Leveling loop because no next duty can be registered, it reports `IsStopped=true / IsLooping=false`; Poetics Factory displayed "AutoDuty is not currently looping" and refused to take over.
- Added a runtime observed-running latch. After the user confirms AutoDuty Leveling and enables Intelligent Leveling, the plugin only arms after it actually observes AutoDuty looping. It then checks AutoDuty's public configuration (`Meta.AutoDutyModeEnum=Looping`, `Meta.DutyModeEnum=Support/Trust`) and requires Stop/Run/SetConfig/GetConfig/status/path IPC recovery to pass while AutoDuty is still active. If recovery IPCs are unavailable, it leaves AD running rather than waiting until after a stop.
- When a previously observed AutoDuty Leveling loop naturally transitions to stopped, the plugin now checks the live job level, the next level-eligible duty, the unsynced average iLvl and a non-empty supported gear plan. It adopts the natural stopped state only when the next duty's requirement is higher; it does not issue another AutoDuty.Stop.
- If AD stopped while a duty is still active, wait for it to end before checking real iLvl. If a duty had already popped after the natural stop, wait it out. For a Stop requested by Poetics Factory while AD was still looping, keep the existing race rescue and restart current territory if a duty pops.
- If the current live average already meets the next duty requirement, no gear purchase is triggered. If there is no supported gear plan, the plugin does not buy unrelated items.
- After the gear workflow completes and the real average iLvl meets the next duty requirement, restore the AutoDuty Looping Leveling configuration with Run then SetConfig(leveling=Support); AutoDuty itself continues to manage the Support/Trust switch.
- Updated Leveling UI copy to explain that the checkbox arms observation while AD is running, then allows Poetics Factory to take over after AD's Leveling loop ends.
- v0.0.65 EquippedItems/native-slot inventory fix retained. Bumped testing package to v0.0.66; Stable v0.0.52 unchanged. Windows build/package and in-game validation pending.


### 2026-12-17 — v0.0.67 authoritative equipped-item detection

- User's screenshot shows the Sage weapon in the visible main-hand equipment slot, but Poetics Factory still reported the old "no matching slot in the 15 loaded Inventory/Armoury containers" message for Item 35779.
- Verified that the v0.0.66 tag source already contains a new mismatch diagnostic that includes `EquippedItems scan found ...`; the exact old message in the screenshot does not match the current v0.0.66 tag source. This points to a stale loaded DLL / stale release installation, but the UI header was also found hard-coded to v0.0.62, so it could not identify the actual assembly loaded.
- Verified against FFXIVClientStructs that `InventoryItem.Slot` is the inventory slot index and `RaptureGearsetModule.GearsetItemIndex.MainHand=0`. Verified Dalamud API 15 public `IGameInventory.GetInventoryItems(GameInventoryType.EquippedItems)`, `GameInventoryItem.InventorySlot`, `BaseItemId`, and `Address`.
- Injected `IGameInventory` into ExchangeProfileManager. It is now the primary equipment snapshot source. The backing `InventoryItem*` address is used to resolve symbolic linked items through the existing resolver, then the native EquippedItems container and `InventoryManager.EquippedItemsInventoryType` are used as a cross-check/fallback.
- Replaced the planner's raw EquippedItems array-only read with the unified map and added a safety gate: if MainHand slot 0 cannot be confirmed, do not plan or purchase equipment from an incomplete equipment scan.
- Reused the same unified map for IsGearUpgradeEquipped, protected target-slot check, item mismatch diagnostics, and equipped count subtraction. If Item 35779 is in Sage MainHand slot 0, it should be recognized as already equipped and no attempted equip/move should occur.
- Mismatch diagnostics now report IGameInventory entries/occupied/resolved counts, native container type/loaded/size, resolved gear slot count, matching slot IDs, and missing unequipped copy count.
- MainWindow now displays the actual assembly version from the compiled assembly, replacing the misleading hard-coded v0.0.62 label.
- Bumped Testing package to v0.0.67; Stable v0.0.52 unchanged. Windows CI and live Sage main-hand verification pending.


### 2026-12-17 23:16 (Asia/Taipei) — v0.0.67 external tester/download audit

- Checked GitHub Release asset counters after publishing `testing-v0.0.67` at 2026-12-17 22:20:18 Asia/Taipei.
- Latest test package `testing-v0.0.67/poetics-factory-latest.zip`: **1 download** at audit time.
- Testing releases `v0.0.53` through `v0.0.67`: **15 release assets, 27 aggregate downloads**. Per-release counts are low (1–3 each); the same person can download multiple versions, so this is not a unique-player count.
- Other recent release counts: `v0.0.66` = 2, `v0.0.65` = 1, `v0.0.64` = 2, `v0.0.63` = 2, `v0.0.62` = 2, `v0.0.61` = 2, `v0.0.60` = 2, `v0.0.59` = 1, `v0.0.58` = 2, `v0.0.57` = 3, `v0.0.56` = 1, `v0.0.55` = 2, `v0.0.54` = 2, `v0.0.53` = 2.
- Repository community signals at audit time: **0 stars, 0 forks, 0 watchers**.
- PR #13 (Intelligent Leveling) had **0 issue comments, 0 inline review comments and 0 review submissions**. The repository issue list contained no player-created bug report for the current test. No external in-game test result or confirmation was found.
- GitHub traffic views/clones endpoints were not available through the connected GitHub access path; no view/unique-clone numbers are claimed.
- Interpretation: the releases are being downloaded, but current evidence does **not** establish that a player other than the project owner downloaded v0.0.67, installed it, or completed an in-game test. Treat the current external tester count as **unconfirmed**, not zero and not one confirmed tester.
- v0.0.67 CI/package/Release and Dalamud Testing mirror validation passed. Stable remains `0.0.52.0`. Live validation of Sage MainHand Item 35779 and the AutoDuty natural-stop → Poetics gear handoff is still pending.
- Follow-up: solicit explicit testers and require a short feedback report (Dalamud plugin version shown in UI, job/level, Item ID/slot, AutoDuty status, and full Poetics Factory diagnostic). Recheck release download counters after testers install; ask them to open a GitHub issue or comment on PR #13 so external feedback can be distinguished from anonymous asset downloads.


### 2026-12-17 2026-12-17 23:27 Asia/Taipei — Published public Beta v0.0.67 and enabled normal Dalamud installation

- User clarified the desired release channel: publish a player-accessible **Beta** and make it installable from Dalamud, not only leave it in the opt-in Testing channel.
- Confirmed the custom repository manifest previously exposed Stable `0.0.52.0` in the regular Install/Update fields while `TestingAssemblyVersion=0.0.67.0` was only available as a Testing build. This meant regular Dalamud users still saw the old version unless they opted in to Testing.
- Created a dedicated Beta build workflow: `.github/workflows/publish-beta.yml`, on branch `beta/poetics-factory-v0.0.67`. The workflow runs Windows .NET 10, installs Dalamud API 15 development assemblies, builds and verifies the packaged assembly/manifest version, uploads an artifact, and publishes a GitHub prerelease.
- Workflow run `50087526760` completed successfully. Published GitHub prerelease **Poetics Factory v0.0.67 Beta** at https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.67. ZIP: https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.67/poetics-factory-latest.zip (160,033 bytes).
- Updated the SIF Shifts shared custom Dalamud repository in GuildhestLooper `main/pluginmaster.json`: `Name=Poetics Factory (Beta)`, `AssemblyVersion=0.0.67.0`, `DownloadLinkInstall` and `DownloadLinkUpdate` point to `beta-v0.0.67`, `IsTestingExclusive=false`. The historical `TestingAssemblyVersion`/Testing URL are retained at 0.0.67 but are not newer than the regular Beta release; normal players do not need the Testing opt-in.
- Updated `.github/workflows/poetics-factory-testing.yml` so its mirror validator expects the public `beta-v{version}` URL for regular Install/Update and preserves the historical Testing URL check.
- Updated SIF Shifts website home/product pages and the legacy mirror README to show v0.0.67 Public Beta, direct ZIP link and the shared Dalamud repository URL.
- Updated the standalone repository README to explain installation: in FFXIV run `/xlsettings`, go to Experimental, add https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json under Custom Plugin Repositories, save, then run `/xlplugins` and search for `Poetics Factory (Beta)`. No Testing opt-in is needed.
- Distribution scope: this is a public Beta in the SIF Shifts **custom Dalamud repository**, not yet accepted into the official Dalamud mainline repository. Players must add the custom repository URL once; after that the plugin is available through Dalamud's plugin installer.
- Beta notice: experimental release; live FFXIV verification is still required for AutoDuty Leveling natural-stop → Poetics exchange → automatic Leveling restore and equipped-slot detection for Sage Item 35779.


### 2026-12-19 — v0.0.68 restore missing Poetics weapons in Gear planner

- User reported that no weapons appeared in the Poetics Factory Gear menu.
- Root cause: `GameDataCatalog` reads equipment correctly, but the Gear UI applies `ExchangeProfileManager.CanPlanItem`, which delegates to `PoeticsVendorCatalog.IsSupportedPoeticsGear` and the strict `PoeticsGearItemCatalog` Item ID whitelist. The Credendum whitelist began at Item 40110 and contained the armor/accessory group only, omitting the direct-purchase IL660 weapon/shield IDs.
- Verified against external item records: Augmented Polaris Point is Item 40090, Augmented Bunny's Crescent 40098, Augmented Ignis Malus 40099, Augmented Higan Shigan 40103, Augmented Cerberus Fang 40105, Augmented Avatar's Scythe 40108, Augmented Dragon's Beard Fists 38691, and Augmented Zwill Crossblades (VPR) 43632. The Credendum direct-purchase weapon/shield sequence is 40090–40109; 40110–40164 remains armor/accessories.
- Added Item IDs `38691`, `40090–40109` and `43632` to `PoeticsGearItemCatalog.Credendum`. They continue through the existing level 90 built-in Cihanti vendor mapping and existing duplicate/owned-gear protection.
- Added a combined `Weapons` filter to `GameDataCatalog.SearchItems` and the Gear UI. It returns equipment with either MainHand or OffHand slot; individual Main Hand and Off Hand/Shield filters remain available.
- Updated the empty-result hint, project/manifest/plugin version to v0.0.68, Windows build workflow, Beta release workflow, README and CHANGELOG.
- Windows build/package and public Beta release have not yet been run at this point. Stable channel remains unchanged until the new Beta asset and manifest pass validation.


### 2026-12-19 — v0.0.68 CI and public Beta release completed

- Final source commit: `0bc9d9641e464892be805d236ae4a35cc28b9fab`.
- Windows .NET 10 / Dalamud API 15 build and package workflow `50367793969` completed successfully. DLL/manifest version verification, package ZIP upload, Testing tag move and Testing Release creation all passed.
- Testing Release: https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.68. ZIP: https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.68/poetics-factory-latest.zip (160,253 bytes).
- Public Beta branch `beta/poetics-factory-v0.0.68` built with the independent publish workflow `50367816537`; Windows .NET 10 / API 15 build, package version check, artifact upload and GitHub prerelease creation all succeeded.
- Public Beta Release: https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.68. ZIP: https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.68/poetics-factory-latest.zip (160,253 bytes).
- The exact IDs were cross-checked against item records: Item 40090 Augmented Polaris Point, 40098 Augmented Bunny's Crescent, 40099 Augmented Ignis Malus, 40103 Augmented Higan Shigan, 40105 Augmented Cerberus Fang, 40108 Augmented Avatar's Scythe, Item 38691 Augmented Dragon's Beard Fists, Item 43632 Augmented Zwill Crossblades. The Credendum weapon/shield range 40090–40109 is now included along with the special job weapon IDs 38691 and 43632.
- Gear UI now exposes a combined Weapons filter for MainHand and OffHand/Shield. Existing Main Hand and Off Hand/Shield filters remain. Search results still pass the existing strict Poetics whitelist and vendor routing; non-Poetics weapons are not made purchasable by this change.
- Stable release channel is unchanged. The SIF Shifts custom Dalamud repository manifest and website are being updated to point regular Install/Update at public Beta v0.0.68; no Testing opt-in is required.
- In-game verification remains pending: verify Credendum weapons appear for multiple jobs at Gear Level 90 and that the Weapons filter returns both weapon and Paladin shield entries. Also confirm a checked item routes to Cihanti and remains protected against duplicate owned copies.


### 2026-12-19 — v0.0.69 Skippy cutscene-safety integration

- User requested an optional Skippy recommendation and automatic temporary disable for human Party Finder runs with strangers, followed by restoration of the previous enabled state after duty exit.
- Inspected official source `BoxuChan/Skippy`: confirmed public IPC `Skippy.IsEnabled` and `Skippy.GetConfig` are read-only. Skippy documents `/skippy off` and `/skippy on`; no IPC setting setter exists.
- Implemented integration in `SkippyIntegration.cs`: read and save original enabled state via IPC; persist a restore lease in Poetics Factory config; issue `/skippy off` before auto-accepting a multiplayer Party Finder duty; verify `Skippy.IsEnabled=false` and wait one second; keep it disabled during duty; after leaving and a two-second grace, issue `/skippy on` only if it was enabled before. Restoration lease survives plugin reloads.
- Skippy is paused as a whole during the run, not just one category, because current public IPC has no configuration write endpoint. Original skip-category choices remain stored in Skippy and become effective again when it is re-enabled.
- If Skippy is absent, continue native GroupManager party-cutscene detection. If installed but IPC/command cannot be queried or disabled state verified, keep BossMod combat locked.
- Dalamud `IPartyList` does not expose a reliable public flag distinguishing random Duty Finder groups from premade groups. Apply conservatively to all Party Finder duties with more than one human player, including premades; this is configurable in the Leveling tab.
- Added final party-state recheck immediately before BossMod combat release and increased stable cutscene-clear wait to three seconds.
- Added Leveling-tab setting/status and Skippy/Hako installation recommendation. Version bumped to v0.0.69. Windows build and live-client testing pending.


### 2026-12-19 — v0.0.70 Party Finder Commence auto-confirmation fix

- User confirmed that Skippy did successfully turn off in the v0.0.69 live test. The Skippy disable/restore integration is not changed in this fix.
- Focused the regression fix only on Duty Finder Party Finder Commence confirmation.
- Root cause in v0.0.69: `TryAcceptDutyPop` set `commenceClicked=true` immediately after dispatching one native click event. That flag stopped subsequent attempts even if the game had not accepted the ready prompt.
- Changed Party Finder to retry the Commence click every 500 ms for a maximum five-second window (up to 10 attempts), while re-fetching the live addon/button on each framework update.
- Added loaded/visible/enabled checks and hardened native click dispatch by validating the event listener, excluding global events, preserving the complete registered AtkEvent and passing initialized AtkEventData.
- The Party Finder flow no longer treats a dispatched event as accepted. It clears the retry state only after the queue reports Accepted or the game starts the duty/area transition. If the popup remains open after the retry window, it asks for manual confirmation and logs the attempt count.
- Duty Support retains its previous one-click flow. Existing Skippy checks, Skippy original-state lease/restore, party cutscene detection, three-second cutscene grace and BossMod safety gates are retained.
- New branch: `beta/poetics-factory-v0.0.70`, based on v0.0.69 beta commit `67840ee86010f7ce804c0987349ad7e5aca7d4f1`.
- Windows .NET 10 / Dalamud API 15 build, package verification and public Beta release pending. In-game test must confirm that the ready prompt is automatically accepted, the queue moves to Accepted, Skippy remains disabled during the duty and its previous state is restored after leaving.


### 2026-12-19 — v0.0.71 Skippy gate and VNAV combat movement ownership

- User supplied a live screenshot from v0.0.70. Duty Ready was visibly open, Commence was available, Auto-accept duty was enabled, but status showed `Waiting for Skippy cutscene safety before commencing`.
- Compared the working Guildhest Looper auto-confirm routine with Poetics Factory. Poetics Factory added a Skippy precondition before the same native Commence operation. `EnsureSafeForPartyDuty` explicitly leaves `IsSafeForPublicDuty=false` when `IsPublicDutySafetyRequired=false`; the controller was incorrectly blocking on the safety flag alone.
- Fixed both Party Finder Commence safety guards to block only when `IsPublicDutySafetyRequired && !IsSafeForPublicDuty`. Required safety remains fail-closed. When the feature is disabled or the detected party is outside its scope, auto-confirm proceeds.
- User also reported that VNAV repeatedly pathfinds back to the Boss during combat, interfering with BossMod dodges and mechanics.
- Root cause in `UpdateVnavBossApproach`: after initial approach, `vnavApproachCompleted` was cleared whenever player-to-Boss distance exceeded `stopRange + 2f`. This caused another `TryVnavMoveCloseTo(boss.Position, ...)` request whenever a dodge/knockback/mechanic moved the player away.
- Added `vnavInitialApproachCompletedThisDuty` as a duty-wide latch and `bossModControlReleasedForCurrentPhase` to track whether BossMod has been restored after a phase/cutscene gate.
- On first successful Boss approach, latch VNAV off for the rest of the duty and hand movement/action control to BossMod. Distance changes no longer clear the approach-complete state.
- On later phase/cutscene gates, preserve the duty-wide VNAV latch. After existing party state, three-second cutscene grace and required Skippy checks pass, release BossMod again without issuing another VNAV route. If an unexpected VNAV-owned route is active, request stop before restoring BossMod.
- Reset the duty-wide latch only in `ResetBossPhaseState`, which is called for a new automation/duty lifecycle; `BeginBossPhaseGate` does not clear it.
- v0.0.71 retains the v0.0.70 Commence retries, native ButtonClick payload validation, initialized AtkEventData and queue-state acknowledgement. Live client testing remains required.


### 2026-12-19 — v0.0.72 stop VNAV immediately when combat begins

- Follow-up hardening to v0.0.71 after reviewing the user's strict requirement that VNAV must never continue to chase the Boss while a battle is underway.
- v0.0.71 already latched VNAV off after the one initial approach reached Boss range, preventing re-pathing after dodges, knockbacks, distance changes and later phase gates.
- Additional edge case: if the game entered `ConditionFlag.InCombat` before that initial VNAV approach had reached its stop range, the current path could still remain active until arrival.
- Added a direct `ConditionFlag.InCombat` check at the start of `UpdateVnavBossApproach`. When combat starts before the initial approach completes, mark the duty-wide VNAV latch immediately; the existing latch branch requests stop for any VNAV-owned route and releases BossMod movement/actions. VNAV stays disabled until the duty lifecycle resets.
- This guarantees that VNAV is only used before combat begins; once FFXIV reports InCombat, movement control returns to BossMod immediately.
- Retains the v0.0.71 Skippy gate fix, Party Finder Commence retry, three-second cutscene grace and phase safety checks.
- Live-client verification required: start combat while VNAV is still moving, confirm its route stops, then verify BossMod can dodge/knockback and that VNAV does not restart.

### 2026-12-19 — v0.0.73 automatic melee Limit Break for The Porta Decumana

- User requested automatic melee LB while avoiding repeated native action dispatches during BossMod dodge movement. The explicit requested cadence is one evaluation/dispatch attempt every three seconds.
- Implemented on branch `beta/poetics-factory-v0.0.73`, based on v0.0.72 commit `ed2b4832770aac2e8f41a72e8dc29e42abf12a4b`.
- Added the independent `AutoMeleeLimitBreakEnabled` configuration option (enabled by default) and configuration migration to version 12; added an On/Off checkbox and status text in the main Duty settings UI.
- Scope is limited to The Porta Decumana territory 348 while bound by duty. Native use is restricted to melee DPS jobs MNK 20, DRG 22, NIN 30, SAM 34, RPR 39 and VPR 41. Tanks, healers, ranged and caster jobs are excluded.
- During phase one, use the highest currently available melee Limit Break as long as at least one bar is filled. Keep allowing phase-one LB while the boss crosses the final HP threshold; enter the intermission hold only after the game reports a cutscene or the boss disappears following the phase-one transition.
- During phase two, hold LB until the actual Ultima cast is detected on the English Action sheet during the low-HP hard-enrage window. The action level is derived from the native party gauge capacity (`LimitBreakController.BarCount`) rather than hard-coding LB3; The Porta Decumana is a four-player Light Party duty, so the expected full-gauge melee action is LB2.
- Use `LimitBreakController.GetActionId` for the player's current job, then verify action availability through `ActionManager.GetActionStatus` before calling `UseAction` against the current Boss target.
- Throttle every native attempt to a minimum three-second interval. Track the local player's position on every framework update and require a 900 ms movement-quiet window (position delta threshold 0.2 yalms) before sending LB. Also require BossMod combat-control handoff, no VNAV-owned/moving route, no cutscene, an active targetable Boss, and no current player cast.
- A successful `UseAction` return is only a dispatch/queue acknowledgement, not proof that LB was consumed. Add a pending-action latch: wait for the shared party gauge to decrease; while waiting, do not resend. Clear after gauge consumption or an eight-second timeout, then allow another retry only on the three-second cadence. If the phase-two full gauge is consumed by any party member/NPC, mark it spent and do not send a duplicate.
- API references checked against the current FFXIVClientStructs and Dalamud API 15 documentation: `LimitBreakController.BarCount/BarUnits/CurrentUnits/IsPvP/GetActionId`, `ActionManager.GetActionStatus/UseAction`, `IPlayerCharacter.Address/ClassJob`, `IBattleChara.IsCasting/CastActionId`, and `IDataManager.GetExcelSheet`.
- Important limitation: BossMod does not expose a public "currently dodging" state through the IPC this plugin uses. The movement-quiet check is a conservative proxy, not a guarantee that every dodge has ended. Live-client testing must verify the Ultima cast row resolves as expected, phase transition detection, LB action targeting and behavior in both Duty Support and Party Finder.
- Public Beta build/release is pending the Windows .NET 10 / Dalamud API 15 workflow. Do not claim in-game validation until the user tests it.

### 2026-12-19 — v0.0.74 fix automatic melee LB blocked by Duty Finder state

- User supplied an in-game screenshot from The Porta Decumana while playing Dragoon. The Boss was targetable at 46.9% HP; auto melee LB was enabled, but the plugin status read: `Automatic melee Limit Break is scoped to The Porta Decumana only.`
- This proves the controller returned at the duty-scope guard before it checked melee job, combat, BossMod ownership, movement stability or LB gauge.
- Root cause in v0.0.73: the scope guard required `clientState.IsLoggedIn && condition[BoundByDuty] && TerritoryType == 348`. The main automation's in-duty detection elsewhere explicitly accepts `ContentsFinder.QueueInfo.QueueState == InContent` as an alternative to `BoundByDuty`, so the two checks could disagree during an active Duty Finder/Party Finder instance.
- Replace the strict `BoundByDuty` requirement with `IDutyState.ContentFinderCondition.RowId == 830` for The Porta Decumana, plus exact `IClientState.TerritoryType == 348` as fallback. The scope remains restricted to the exact duty/territory, not all duties.
- Improve diagnostics by showing current ContentFinderCondition row ID and TerritoryType when out of scope, and showing the filled/maximum LB bar count while waiting for the first bar.
- Correct the settings UI text from 'full LB3 gauge' to 'full party-size gauge (LB2 in this four-player duty)'.
- Retain the 3-second attempt throttle, 900 ms movement-stability guard, BossMod combat ownership check, shared-gauge acknowledgement and pending-action latch.
- Screenshot shows player as Dragoon in The Porta Decumana, targetable Boss at 46.9% HP. User was testing Party Duty Finder mode.
- Windows .NET 10 / Dalamud API 15 CI and live test pending. Verify the status advances beyond the scope message to role/gauge readiness, then verify phase-one LB and phase-two LB timing.


---

## 2026-12-19 — Poetics Factory v0.0.77 Beta: NPC category menu and Party Finder threshold handoff

### User-reported issues
- Weapon exchanges were attempting to read/select the weapon listing before stepping through the NPC dialogue's Weapons category.
- Party Finder Poetics farming reached the configured 1,900 threshold but did not reliably start the vendor exchange.

### Changes
- VendorShopOpener recognizes the NPC's intermediate Weapons / Armor / Accessories category menu, selects the category matching the requested item slot, then continues to the exact tier-specific Poetics route.
- If a generic Poetics exchange parent entry is shown first, select it and process the newly exposed category menu on the next update.
- Preserve exact Item Level matching for tier routes and refuse ambiguous options.
- Party Finder threshold handoff forces leave after a completed run even when AutoLeaveAfterDuty is disabled.
- If the duty exits without a completion event after the threshold is reached, start the gear exchange once outside the duty rather than stopping without a handoff.
- When no checked missing gear exists at the threshold, pause farming and request a Gear planner correction instead of silently resuming.

### Validation
- Windows .NET 10 / Dalamud API 15 build and package verification required.
- Live client test remains required for the NPC dialogue sequence and multiplayer duty-exit handoff.

### 2026-12-20 — v0.0.78 fix weapon exchange using the wrong Currency Exchange Weapons tab

- User supplied a screenshot showing the native `Currency Exchange` window on the `Weapons` tab with the message `No items are available for exchange.` User explicitly corrected the workflow: weapons are not bought from this generic Currency Exchange page; the correct flow is to speak to the NPC, select the first explicit Weapons exchange dialogue option, then choose the weapon from the dedicated list.
- Root cause in v0.0.77: `VendorShopOpener.TryStart` treated any open supported exchange window as `shopAlreadyOpen`, even if it belonged to the wrong UI/context or did not contain the requested weapon. `VendorShopOpener.Tick` then processed `shopReader.IsShopOpen` before reading `SelectString` / `SelectIconString`, so an open `ShopExchangeCurrency` window blocked the NPC dialogue route. The code also called `TrySelectCurrencyExchangeItemPage` for weapons and treated the default Weapons tab as the expected purchase page.
- v0.0.78 now closes `ShopExchangeCurrency` for weapon requests and performs the direct NPC interaction instead. An already-visible NPC menu is reused rather than firing another interaction. If a weapon request reaches an open generic Currency Exchange without a live NPC menu, the generic window is closed and dialogue resolution resumes.
- The shop opener now snapshots and prioritizes live `SelectString` / `SelectIconString` menu entries before processing any open shop. It selects the explicit Weapons dialogue category, then resolves the requested item-level Poetics route. Every Main Hand and Off Hand request uses the Weapons route, including level 50 weapons (no fallback to DoW/DoM gear route).
- The shop can only be marked ready for a weapon after the exact requested Item ID appears in the current live Item Exchange listing. Generic Currency Exchange is never a valid ready state for a weapon.
- `ExchangeProfileManager` now refuses to start or continue automatic purchasing of a weapon while the generic Currency Exchange UI is active. This is fail-closed and must not mark the item as merely unavailable or skip to the next item.
- Armor and accessory Currency Exchange tab handling is retained. Inventory delta, Poetics deduction and native confirmation checks remain unchanged.
- Build and live-client validation pending. Test a weapon-only profile and a mixed armor+weapon profile; confirm the NPC dialogue category route and exact listing detection; verify no purchase begins while the generic Currency Exchange window is active.

### 2026-12-20 — v0.0.79 preserve the valid Currency Exchange window after NPC Weapons selection

- User screenshot shows Cihanti at Radz-at-Han and an NPC `SelectString` menu with entries including `Allagan Tomestones of Poetics (IL 630 Weapons)` and `Allagan Tomestones of Poetics (IL 660 Weapons)`, alongside DoW/DoM and Other routes. The Gear UI reports an automatic vendor route stopped with `Vendor route ended without opening the exchange shop`; user reports the exchange page opened and immediately closed.
- Root cause in v0.0.78: the weapon-specific guard closed `ShopExchangeCurrency` whenever a weapon request was active and no NPC SelectString/SelectIconString menu was visible. That incorrectly assumed that this addon is always the wrong generic page. After choosing the explicit NPC `... (IL 660 Weapons)` route, the correct weapon offers can appear in the same native `ShopExchangeCurrency` addon. The guard therefore closed the intended shop immediately after the successful NPC menu selection.
- v0.0.79 adds `weaponExchangeRouteSelected` to `VendorShopOpener`. It is reset for each route, then set when the plugin selects the explicit Weapons category, the exact localized weapon option, or an exact Poetics Weapons/Item Level route. `ShopExchangeCurrency` is preserved once that selection has occurred; the plugin checks the exact requested Item ID in the live offers before setting `ShopReady`.
- A pre-existing Currency Exchange window is still closed at route start if the requested weapon is not in the live offer list and no NPC Weapons route has been selected. If the exact requested weapon is already visible in an open Currency Exchange window, the opener reuses it instead of closing it.
- Timeout diagnostics now include the selected NPC menu entry, whether the Weapons route was selected, and the live offer parser's status/offers. Automatic purchase remains fail-closed and requires exact Item ID match.
- Armor/accessory flow is unchanged. No modification to Poetics farming, AutoDuty, BossMod, Skippy or melee LB.
- CI and live-client validation pending. Test Cihanti / IL660 Weapons: route must leave the resulting ShopExchangeCurrency window open, identify the requested weapon offer and only then permit the purchase. Also retest an unrelated empty Currency Exchange window at route start; it should still be dismissed.

### 2026-12-20 — v0.0.80 make automatic purchase accept the route-selected weapon listing

- During final cross-flow review of the v0.0.79 route-latch fix, found that two existing v0.0.78 guards in `ExchangeProfileManager` still rejected every weapon whenever `shopReader.IsCurrencyExchangeShop` was true. This would block even the correct NPC-selected ShopExchangeCurrency window after the exact weapon had appeared in live offers.
- `StartAutomaticPurchaseCore` now rejects a Currency Exchange weapon queue only when the exact first requested weapon Item ID is absent from the active live offers. If the exact item is listed, the native shop context is considered valid and the normal purchase state machine may begin.
- `TickAutomaticPurchase` now applies the same exact-item test for each weapon: allow the weapon when its exact Item ID is present; stop with all live offers in the diagnostic only when the target is absent. This prevents both false rejection of the correct NPC-selected shop and accidental purchase/skip on an unrelated empty page.
- v0.0.80 bundles this purchase-gate correction with v0.0.79's `weaponExchangeRouteSelected` latch that prevents closing the valid ShopExchangeCurrency addon after the NPC's explicit Poetics Weapons menu option.
- Live test must confirm Cihanti IL660 Weapons route: correct shop remains open, exact Dark Knight weapon item appears, purchase is allowed, and successful transaction is still verified by currency deduction plus inventory delta. Empty/wrong Currency Exchange page must still fail closed.

### 2026-12-20 — v0.0.81 retry NPC weapon selection and prevent re-interaction from dismissing shop

- User supplied a second live screenshot from Cihanti. The NPC SelectString still displayed choices including `Allagan Tomestones of Poetics (IL 660 Weapons)`. The plugin status indicated that this option had been selected and was waiting for the exchange shop, but the shop closed/disappeared and the workflow then stopped with `Vendor route ended without opening the exchange shop`. User reports the plugin re-interacts with the NPC afterwards but does not select the option again.
- v0.0.80 root cause candidates confirmed in code: (1) each NPC menu option was sent through `FireMenu` only once; `lastSelectedMenu` then permanently suppressed another callback while the same menu stayed visible, even though the game may not have advanced. (2) interaction retry ran whenever no parsed shop and no SelectString menu were detected. `InclusionShopReader.Refresh` can temporarily report `IsShopOpen == false` while the native ShopExchangeCurrency/ Inclusionshop addon is already visible but its AtkValue offer data is not ready; a repeated `InteractWithObject` during this interval can close/replace the just-opened shop and reopen NPC dialogue.
- v0.0.81 adds bounded NPC menu callback retries: the same selected option is re-dispatched at most three times with a 1.5-second interval. Callback bool is logged as acknowledgement but the actual state transition is still verified by observing the next menu or exact live item offer. Exhaustion reports the option and attempt count; it does not spam or infinitely click.
- `InclusionShopReader.HasVisibleExchangeWindow` now detects visible native `ShopExchangeCurrency` and `InclusionShop` addons regardless of whether their data arrays are fully ready.
- `VendorShopOpener` waits when a native exchange addon is visible but offer data is not parsed. It no longer re-interacts with the NPC once a menu selection has been sent, or while either exchange addon is visible. This prevents repeated NPC interaction from dismissing the newly opened exchange window.
- If the exact requested weapon Item ID appears in live Currency Exchange listings, the opener marks the shop ready immediately even if a stale SelectString addon remains visible.
- Gear workflow failure diagnostics now include shop opener status, addon visibility, parsed-reader status and the exact live offer rows.
- Exact-item purchase gate, native SelectYesno/item-bearing confirmation validation, Poetics deduction and inventory delivery verification remain intact.
- CI pending. Live test must exercise Cihanti IL660 Weapons: option should advance, no repeated NPC interaction while shop loads, item should be detected and purchase started only on exact Item ID. If the game callback does not advance after three attempts, status and log must show attempts and callback acknowledgement.


### 2026-12-20 — v0.0.82 prioritize visible Currency Exchange window during NPC Weapons transition

- User reports that the NPC Weapons exchange page now opens and stays visible, but the plugin immediately switches it to another page and then stalls.
- Source review found a transition race in `InclusionShopReader.Refresh`: the Currency Exchange branch was entered only after the addon was fully ready. If `ShopExchangeCurrency` was already visible but still initializing, the reader could fall through and parse a still-visible/stale `InclusionShop` addon. `VendorShopOpener` could then invoke `TrySelectItemPage`, which uses `AgentInclusionShop.SelectCategory` / `SelectSubCategory`, while the newly opened weapon page was taking ownership of the UI.
- Another race existed in the reader's 400 ms cache throttle: a cached InclusionShop snapshot could be returned on the same frame the Currency Exchange addon became visible, before the parser noticed the new window.
- `InclusionShopReader.Refresh` now checks native Currency Exchange visibility before the cache early-return and forces a scan whenever that visibility changes. A visible-but-not-ready Currency Exchange addon owns the UI immediately; the reader clears stale offer data and does not fall through to InclusionShop parsing.
- `VendorShopOpener.Tick` now waits on every visible-but-unparsed native exchange window regardless of whether a stale SelectString / SelectIconString menu remains visible. While waiting, it dispatches no additional NPC menu callbacks and cannot trigger InclusionShop category/subcategory selection.
- Exact target Item ID detection remains the readiness gate. The existing bounded menu retries, weapon route latch, fail-closed purchase validation, native confirmation checks, exact Poetics deduction and inventory delivery verification are preserved.
- Armor/Accessories Currency Exchange tab handling is unchanged after the weapon route is resolved.
- Source branch: `beta/poetics-factory-v0.0.82`. CI and live-client verification pending. Test Cihanti's NPC Weapons route with the target offer initially absent, verify the page is not changed during addon initialization, then confirm the exact target listing appears and only then purchase. Retest mixed weapon + armor/accessory profiles.


### 2026-12-20 — v0.0.83 choose the NPC route from missing gear and re-approach before reopening

- Review of the user's v0.0.82 game recording shows the saved Cihanti plan has the Augmented Blood Rapture weapon already owned (To acquire 0 / Owned 1), while selected Augmented Credendum armor pieces remain missing.
- Despite that, the Gear workflow selected the NPC option `Allagan Tomestones of Poetics (IL 660 Weapons)`. Source review traced this to `VendorShopOpener.TryStartForProfile`, which picked the first enabled item ordered Weapons → Armor → Accessories without considering `GetMissingCount`. The vendor was therefore opened for an already-owned weapon rather than the first missing armor item; the subsequent purchase queue correctly skipped the owned weapon and began with armor, leaving the shop on the wrong NPC route.
- `ExchangeProfileManager.FindFirstMissingTargetItemId` now selects the first genuinely missing enabled target using the same Weapons → Armor → Accessories ordering as the purchase queue.
- `StartNextGearExchangeVendor`, manual vendor shop opening and manual travel now pass that exact missing Item ID through `VendorNavigationController`. The navigation controller carries the Item ID to the final NPC interaction so the NPC's dialogue route matches the intended purchase queue.
- The recording also shows the preceding run stopped with `Cihanti is 6.9 yalms away`. The old between-item recovery in `TickAutomaticPurchase` called `VendorShopOpener.TryStart` directly after the native shop closed, which fails beyond the 4-yalm interaction range. It now restarts `VendorNavigationController` for the next queued item, waits through navigation/approach/shop opening, and then resumes the same purchase queue.
- v0.0.82's native Currency Exchange visibility lock, 400 ms cache-transition check, stale InclusionShop protection and exact target Item ID purchase gate are retained.
- CI and live-client testing pending. Verify armor-only plan with an owned weapon, mixed weapon+armor order, and between-purchase reopen when farther than 4 yalms.


### 2026-12-20 — v0.0.84 resume the previous farm after an exchange currency shortfall

- The user's in-game v0.0.83 test confirmed that the NPC route and item exchange now succeed, but a later selected item can still fail when the current balance is too low. The captured status was: purchase sequence stopped at Cihanti; the next item needed 345 Poetics, with 85 spendable after reserve. The main automation status then remained paused instead of queueing another duty.
- Source review traced the missing recovery to `DutyAutomationController.Update`: the `resumeAfterGearExchange` handoff only resumed when the workflow outcome was `Completed` or `NoWork`. A verified currency shortfall is represented as `Failed` with `RequiredCurrencyShortfall > 0`, so the code fell through to the permanent paused status.
- v0.0.84 adds a shortfall-specific recovery branch for threshold-triggered exchanges. It refreshes the live balance, chooses a retry threshold equal to the greater of the configured threshold and current balance plus the exact shortfall, and resumes the previously active farming mode (NPC Duty Support or Party Duty Finder). Once that retry threshold is reached, the normal threshold handoff starts another gear exchange pass.
- The retry threshold is transient and cleared on a later stop/successful handoff. If the balance cannot be read, the configured threshold is disabled, or the target would exceed the 2,000 Poetics cap, the plugin remains paused with a diagnostic rather than silently looping.
- This recovery applies to the threshold-farming handoff. Manual gear-only exchanges remain manual; Intelligent Leveling already has its own shortfall-to-Poetics-farming path.
- Branch: `beta/poetics-factory-v0.0.84`. Build and in-game verification pending. Test a partially affordable selected gear plan, verify the previous farm mode re-queues, then confirm the remaining exchange starts again once the retry target is reached.


### 2026-12-20 — v0.0.85 direct prompt detection and persistent Commence retries

- Follow-up source inspection identified a second gap: automatic Commence handling was reached mainly through `QueueState.Ready` or `ConditionFlag.WaitingForDutyFinder`. A visible native `ContentsFinderConfirm` prompt could therefore be missed if queue-state flags temporarily lagged the UI.
- The v0.0.85 update now checks the live native Commence addon directly before relying on the queue-state branch. When the Party Finder prompt is visibly open and the player is not already in a duty, it invokes the same guarded confirmation routine.
- The confirmation routine still validates addon readiness, visibility, button enabled state, Skippy public-party safety and the native ButtonClick event. Only the Duty Finder `Accepted` state or actual duty-area transition is considered success.
- Retry timing now starts only after the first successful native click dispatch. The fast phase lasts up to 15 seconds / 30 dispatches; after that, one-second retries continue while the prompt remains available. Missing/ambiguous native event warnings are throttled to once per five seconds.
- Branch: `beta/poetics-factory-v0.0.85`. Build and game-client validation pending. User reported a real Duty Finder penalty after a Commence prompt was not automatically accepted; the latest version is intended to prevent the previous early retry exhaustion and state-trigger gap.


### 2026-12-20 — v0.0.86 implementation and release verification

- Final source changes on `beta/poetics-factory-v0.0.86` include the threshold-cycle fix, the missing-selected-gear predicate, and Overview diagnostics for both the effective retry threshold and whether selected gear remains missing.
- Relevant commits: controller logic `02962f4a60545bb047646bfbf2c2b0222cbaa9b1`; manager predicate `5ba85a8d4ebf03bc9fefaa1b4112dbf6614ccaa9`; Overview UI `96410dab88b7e5df225cfabac70c1be3a6c783eb`; version / release workflow head `c84b11e334098e12531af24ac2404cfa2c525b71`.
- GitHub Actions Beta run `50618893607`: **success**, .NET 10 / Dalamud API 15 build, package-version verification, artifact upload and Beta release upload completed.
- GitHub Actions Testing run `50618893610`: **success**, restore, build, DLL/manifest version check, ZIP package and Testing release completed.
- Public Beta: <https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.86> — ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.86/poetics-factory-latest.zip>.
- Testing: <https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.86> — ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.86/poetics-factory-latest.zip>.
- Custom repository and SIF Shifts website were updated to `0.0.86.0`; mirror verification / Pages deployment pending at the time of this entry.
- Still pending: in-game verification of the full cycle with a configured 1,000-Poetics threshold, checked missing gear, partial purchases, successful resume and next threshold handoff. Do not equate CI success with live-client behavior.


### 2026-12-20 — v0.0.87 dedicated weapon NPC route correction

- User supplied an in-game screenshot from Hismena in Idyllshire while the Shire (level 60 / iLvl 270) weapon route was requested. The native Currency Exchange window displayed the default Weapons tab but "No items are available for exchange." The user reports the plugin appears to use the current page rather than closing it and reopening the NPC dialogue to select the dedicated Weapons exchange option.
- External game vendor reference confirms Hismena's actual dialogue includes separate "Allagan Tomestones of Poetics (IL 270 Weapons)" and corresponding DoW/DoM item-level routes, and the IL270 Weapons live offer list includes Shire weapons. The dedicated NPC dialogue entry is distinct from simply viewing the generic Currency Exchange Weapons tab.
- Source review of `VendorShopOpener.Tick` found a risky route latch: the short generic NPC category option "Weapons" set `weaponExchangeRouteSelected = true` before the game had confirmed that the level-specific weapon route was selected. The state machine could then retain an empty default Currency Exchange page. The parser also prioritized simple category options before a dedicated item-level Weapons entry when both appeared in the menu.
- v0.0.87 changes the selection priority: direct exact weapon-name entries and exact `Poetics (iLvl N Weapons)` options are preferred over a generic Weapons category. A generic Weapons category is now treated only as an intermediate dialogue step and does not set the route latch.
- If a parsed Currency Exchange Weapons page does not contain the exact requested weapon Item ID, the plugin closes the page and returns to the NPC dialogue even if a stale NPC menu is visible or an earlier generic callback was dispatched. Exact target Item ID presence remains mandatory before purchase.
- `TrySelectNpcMenuOption` now returns the native callback acknowledgement so the dedicated route latch is only set after the dedicated weapon menu option dispatch was accepted. The live offer match remains the final readiness check.
- Applies generically to all five supported Poetics tiers: Ironworks iLvl 130, Shire iLvl 270, Scaevan iLvl 400, Cryptlurker iLvl 530 and Credendum iLvl 660.
- Branch: `beta/poetics-factory-v0.0.87`; in-game validation pending. Do not claim game-side fix until the exact requested Item ID appears in Hismena's live weapons offer list and purchase verification succeeds.


### 2026-12-20 — v0.0.87 CI and release verification

- Beta workflow run `50620196578` completed successfully on commit `def831bc5f6cbe10fbde131f3a32beaf4ae04a05`. Restore/build, DLL and manifest version verification, artifact packaging and public Beta Release upload passed.
- Testing workflow run `50620196580` completed successfully on the same commit. Restore, .NET 10 build, DLL/manifest comparison, ZIP packaging and Testing Release upload passed.
- Public Beta release: <https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.87> — ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.87/poetics-factory-latest.zip>.
- Testing release: <https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.87> — ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.87/poetics-factory-latest.zip>.
- `GuildhestLooper/main/pluginmaster.json` now advertises `AssemblyVersion` / `TestingAssemblyVersion` `0.0.87.0`; manifest update commit `8fa185be653e898d0c22b902475195854c14398a`.
- Poetics Factory detail-page update commit `c46d4f5d7bfa892afeb4f1e33c0a37cb2aecbdb5`; homepage update commit `9041068a07fb4d4c7bc7ec48b880941a13a41ede`. GitHub Pages deploy run `50620482830` completed successfully. Legacy mirror verification run `50620405063` completed successfully.
- Build/Release and deployment are verified. The user still needs to verify in the live client that Hismena's Shire IL270 weapon menu selects the exact NPC Weapons dialogue, that the correct live offer appears, and that the transaction is verified by Poetics deduction plus inventory delivery. Also test Ironworks, Scaevan, Cryptlurker and Credendum weapon routes after the Shire case succeeds.


### 2026-12-20 — v0.0.88 reduce frame-rate IPC load and add safety recovery

- The user reported a new unattended run ending in a Duty Finder abandonment penalty, character T-pose / movement lock, FFXIV crash, and a simultaneous Chrome crash. The screenshot also shows Poetics Factory v0.0.87 automation active and Stylist reporting that some Shire gear could not be placed because the corresponding Armory slots had no free space.
- The screenshot alone does not establish that Poetics Factory caused the crash, nor can it distinguish a game process failure, plugin exception, GPU/driver reset, or another plugin interaction. The duty penalty indicates the client left an active duty unexpectedly, but the image contains no crash stack or timeline.
- Source review found a concrete, avoidable IPC load risk: `Plugin.OnFrameworkUpdate` called all duty/vendor state machines every framework frame. During the party cutscene/phase wait, `UpdateBossPhaseApproach` repeatedly calls `TrySuppressBossModForApproach`; `CombatPluginIntegration.TryForceAiConfig` then queried BossMod AI configuration for `ForbidMovement`, `ForbidActions` and `AllowActions` on every call. At 60–70 FPS that can produce hundreds of cross-plugin configuration IPC reads per second while waiting. `SkippyIntegration.EnsureSafeForPartyDuty` also queried status/config without a bounded cadence in its initial safety-acquisition path. `StylistIntegration.Update` polled `Stylist.IsBusy` every framework frame while a gearset update was pending.
- v0.0.88 moves the game-state, vendor, purchase and duty state machines to a 100 ms (10 Hz) scheduler. Their existing state-specific timers remain in place: Commence confirmation, NPC menu retries and purchase-confirmation retries keep their dedicated intervals. Poetics balance and inventory readers retain their own 750 ms / 2 s caches.
- BossMod AI values now use a verified-value cache for repeated phase-gate calls. The existing 3-second combat preflight forces fresh IPC reads so external changes remain detectable. Cache state is cleared when previous BossMod configuration is restored.
- Skippy public-party safety checks are limited to 250 ms; Stylist busy-state checks are limited to 500 ms. VNAV status/stop processing follows the 10 Hz core tick.
- A managed-exception boundary now protects the framework update. Unexpected exceptions stop automation and exchange, stop vendor navigation/shop opening, request VNAV stop, best-effort restore BossMod and release TextAdvance control, then apply a 5-second retry backoff. Slow core ticks over 80 ms generate a warning no more than once per 10 seconds with duty/automation/exchange context.
- Residual limitation: native access violations, GPU driver resets, system-level memory exhaustion and hard process freezes cannot be recovered by a managed try/catch. A complete diagnosis still needs the matching Dalamud log, FFXIV crash report and Windows Reliability Monitor / Event Viewer entry around the failure time. Stylist's Armory free-slot skips are recorded as a separate inventory/gearset issue and are not proof of the crash cause.
- Branch: `beta/poetics-factory-v0.0.88`; Windows .NET 10 / Dalamud API 15 build and live-client verification pending.


### 2026-12-20 — v0.0.88 build, release and repository verification

- Latest source branch: `beta/poetics-factory-v0.0.88`; source / documentation commit for this verification: `16582d2fe8e7cdf2671491b4a6d15a3300fee1a2`.
- Beta Actions run `50627304158`: completed **success**.
- Testing Actions run `50627304198`: completed **success**.
- Public Beta release `beta-v0.0.88` is published with `poetics-factory-latest.zip` (183,615 bytes): <https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.88/poetics-factory-latest.zip>.
- Testing release `testing-v0.0.88` is published with `poetics-factory-latest.zip` (183,230 bytes): <https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.88/poetics-factory-latest.zip>.
- `GuildhestLooper/main/pluginmaster.json` updated to `AssemblyVersion` / `TestingAssemblyVersion` `0.0.88.0`; install/update/testing links point to the matching 0.0.88 ZIPs. Manifest commit: `b3c1868a201b6b465afd578f23aa703ca9430b0c`; legacy mirror verification run `50627636310`: success.
- Poetics Factory detail page update commits: `240fa42f1b76f929adb404c71451fdf11e0dd7bd`, `fb82c21fb9ad2d2253abbae32dc73cc5d3e32af6`, and final Chinese-version correction `5b2cdcfbd8d5416fbca9bfda7a0310ee2b7900b1`. Homepage update commit: `113ef70dd7aaed6522b07883c5e5000f599ad53f`.
- GitHub Pages final deploy run `50627710818`: completed **success** on the final website commit. A previous attempt `50627689640` failed after artifact upload because the Pages deploy step could not retrieve artifact metadata; rerunning deployment produced a successful final run. This was a Pages deployment infrastructure/API issue, not an HTML build failure.
- Final manifest and both website pages were fetched and checked: all display / link to 0.0.88, and the detail page includes the 10 Hz runtime / bounded IPC feature.
- In-game stability validation remains pending. Do not state that the T-pose or FFXIV/Chrome crash is fixed or proven to have been caused by this plugin. Need correlate matching Dalamud log, FFXIV crash report and Windows Reliability Monitor / Event Viewer if the issue recurs.


### 2026-12-21 — v0.0.89 clarify the farming / exchange handoff on Gear tab

- The user reported that after a partial purchase stopped due to insufficient Poetics, farming appeared not to resume. The v0.0.88 screenshot showed: Automation Active, "Queued for The Porta Decumana", the game chat reporting duty registration complete, and the previous Gear Workflow status still showing a Hismena insufficient-currency stop.
- Source review of `DutyAutomationController.Update` confirmed that after a verified currency shortfall it calculates a retry threshold and calls `Start(resumeFarmingMode)`. In Party Finder mode, the normal queue branch calls `QueuePortaDecumana`, which submits `QueueDuties` and sets the current status to "Queued for The Porta Decumana." Thus the screenshot represented a queue request / waiting-for-match state, not evidence that the controller was still held in the gear-exchange phase. A queued request does not imply a Commence prompt has already appeared.
- The Gear tab previously displayed `exchangeProfiles.GearWorkflowStatus` under a generic "Selected gear exchange" heading. Because `WorkflowOutcome` and `GearWorkflowStatus` preserve the prior shortfall outcome after farming resumes, the warning looked like a current stop even while automation was active.
- v0.0.89 adds a read-only `ActiveFarmingMode` controller property and separates three UI concepts: (1) Current farming status, including live active mode and explicit Party Finder "Queued — waiting for a match"; (2) Last gear exchange result, clearly historical and retaining the exact prior shortfall; and (3) current Poetics / effective next exchange trigger / missing selected gear.
- No Duty Finder queue, Commence, purchase, or farming control logic is changed. The goal is to accurately present the existing handoff rather than alter queue submission based on this screenshot.
- Branch: `beta/poetics-factory-v0.0.89`. Build and in-game UI verification pending.


### 2026-12-21 — v0.0.89 CI / release / custom repository verification

- Source branch: `beta/poetics-factory-v0.0.89`.
- Final source and AI handoff commit: `e104b63d25c4d7fbb0ee7647f39fc33de99154b8`.
- Beta GitHub Actions run `50706542777`: **success**; .NET 10 restore/build, package/version verification, artifact upload and Beta Release publish all passed.
- Testing GitHub Actions run `50706542823`: **success**; build, package verification and Testing Release publish passed.
- Public Beta tag: `beta-v0.0.89`; ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.89/poetics-factory-latest.zip> (184,494 bytes).
- Testing tag: `testing-v0.0.89`; ZIP: <https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.89/poetics-factory-latest.zip> (184,107 bytes).
- Custom repository `GuildhestLooper/main/pluginmaster.json` updated to `AssemblyVersion` / `TestingAssemblyVersion` `0.0.89.0`, and install/update/testing links point to the matching 0.0.89 ZIPs. Commit: `364a1ff0354fff64fdb29bbb5b5cecea4f028ad6`. Mirror verification run `50706760646`: success.
- Detail page commit: `003717f61d9ec73c6a5f14c4f9f9c959e5dc913b`; homepage commit: `9b444e81b444e5adcc2380cfa78ea98c0caa6763`. GitHub Pages deploy run `50706775288`: success.
- Final file verification confirmed pluginmaster version/URLs, detail-page VERSION 0.0.89 and feature tile "Live farming and exchange status separation", and homepage VERSION 0.0.89 / corresponding feature bullet.
- In-game UI validation pending. The update is presentation-only: queue, Commence, and exchange control state machines were not changed. Test after a partial currency shortfall and confirm Gear shows current Party Finder "Queued — waiting for a match" while separately retaining the last Hismena shortfall result.


### 2026-12-21 — v0.0.90 resume farming after an exhausted / deferred vendor exchange

- The user reported another unattended run stopping after partial gear purchases. The screenshot showed current Poetics 300 / 2,000, configured purchase trigger 1,900, selected iLvl 400 Scaevan gear still missing, and the exact workflow failure: "Could not continue to the next Poetics vendor: Lifestream rejected the teleport request to Rhalgr's Reach."
- Source review found three handoff gaps in v0.0.89:
  1. No-work at threshold explicitly cleared resumeAfterGearExchange and paused farming.
  2. A complete multi-vendor pass with some unavailable live offers returned WorkflowOutcome.Failed and had no separate "pass exhausted" signal for the normal farming controller.
  3. DutyAutomationController.Update resumed only for Completed/NoWork or a verified currency shortfall. A Lifestream route rejection fell through to "Farming remains paused", leaving resumeAfterGearExchange active indefinitely.
- Current Lifestream source documents Lifestream.IsBusy() and Lifestream.Teleport(uint, byte); its teleport implementation can return false when the player cannot currently teleport (for example, action unavailable or animation locked). A false return is therefore not proof that the destination route is permanently invalid. Source references: NightmareXIV/Lifestream IPCProvider.cs and Services/TeleportService.cs.
- v0.0.90 checks the optional Lifestream.IsBusy IPC before sending a teleport. Busy / rejected requests are retried every five seconds for up to eight attempts / one minute by a new WaitingForTeleportRequest navigation phase. If the request still cannot be accepted, navigation marks the failure as a deferred Lifestream rejection instead of silently treating it as a completed vendor route.
- ExchangeProfileManager now exposes IsDeferredVendorTravelFailure and IsExchangePassExhausted. It sets the deferred flag when Lifestream retries expire, marks the pass exhausted after every configured vendor has been visited, and marks NoWork as an exhausted pass.
- DutyAutomationController now resumes the previous farming mode after no missing checked gear (NoWork), a completed pass where some selected items were unavailable in live offers, a Lifestream vendor route deferred after bounded retries, or a currency shortfall including when the computed target exceeds the 2,000 Poetics cap (in that case it resumes farming but suppresses immediate retry loops until the balance drops below the configured trigger).
- The retry target for a non-currency deferral is the greater of the configured trigger and the live balance + 100, capped at 2,000. This ensures that a route failure while balance is already above the normal trigger cannot cause an immediate vendor retry loop on every farming update.
- Safety-critical failures (unreadable inventory, logout, missing dependencies, unverified purchase state) continue to pause rather than issue unsafe purchases.
- Branch: beta/poetics-factory-v0.0.90; commit tested: 9311592888e979469b3622fde7f07c3c8baad69a.
- Beta Actions run 50784547687: **success**. Testing Actions run 50784547818: **success**. Both restored and compiled on Windows .NET 10 / Dalamud API 15, passed DLL/manifest version checks, packaged ZIPs and published releases.
- Public Beta tag beta-v0.0.90: <https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.90>; ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.90/poetics-factory-latest.zip> (186,186 bytes).
- Testing tag testing-v0.0.90: <https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.90>; ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.90/poetics-factory-latest.zip> (185,800 bytes).
- Custom repository pluginmaster updated to AssemblyVersion / TestingAssemblyVersion 0.0.90.0 and matching Beta / Testing URLs. Commit 9b20f77e656453829a9a927901ee008488760858; mirror verification run 50784993363: **success**.
- Poetics Factory detail page commit 9882bda5464ede3b3ab8d00df79a2e5f657e8861; SIF Shifts homepage commit e4e90fa1130bd4804fe3ecda5104e4a111567165; final GitHub Pages deploy run 50785111716: **success**.
- Final fetched files verify pluginmaster and both website pages display / link to 0.0.90 and describe automatic farming recovery after an exhausted exchange or deferred Lifestream vendor route.
- Live-client validation remains pending. In particular test a Lifestream-rejected transfer while multiple vendor profiles remain, no-work at threshold, unavailable shop offers after all vendors, and a currency shortfall. CI success does not prove those in-game flows yet.


### 2026-12-21 — v0.0.91 Moogle Treasure Trove priority mode

- User asked to pause the unresolved Enna / Scaevan shop-offer issue and first add a mode for farming Moogle Treasure Trove tomestones through real-player Party Duty Finder runs only.
- Added persistent config property `MoogleTomestonePriorityMode`; configuration schema version is now 13.
- Farming tab exposes "Prioritize Moogle Treasure Trove tomestones (Party Duty Finder only)". While active, the selected farming mode is forced to Party Finder and the NPC Duty Support radio option is hidden.
- Starting via the normal UI button or `/pf start npc` resolves to Party Duty Finder while the mode is enabled.
- The Poetics balance, configured exchange threshold, reserve, and selected gear plan no longer interrupt the manual Party Duty Finder loop. The threshold handoff guard is explicitly bypassed.
- `ExchangeProfileManager.StartGearExchangeWorkflow` and `StartAutomaticPurchaseCore` reject new automatic / manual gear purchase operations while Moogle mode is enabled. AutoDuty gear exchange and passive Intelligent Leveling monitoring are also disabled while the mode is active.
- Enabling the mode cancels any active gear exchange / purchase queue. If the previous farming loop was paused waiting for exchange, Party Duty Finder starts automatically. If Party Duty Finder was already active, it continues without a restart. If NPC Duty Support was already active, it is allowed to finish; at the first safe point outside that duty, the controller stops the NPC loop and starts Party Duty Finder. An unexpected NPC duty exit without a completion event follows the same safe switch path.
- Enabling Moogle mode is rejected while the separate AutoDuty leveling / gear handoff is active; it will not interrupt that workflow unsafely. The mode is otherwise persistent across plugin reloads. The existing AutomaticLevelingEnabled and AutoDutyLevelingModeConfirmed preferences are preserved; their watcher is skipped only while Moogle mode is active and resumes if Moogle mode is disabled.
- Turning the mode off restores the original selected farming mode controls and threshold-driven Poetics gear exchange behavior. Existing gear selections and Poetics settings remain saved.
- Scope: this is a new Party Duty Finder mode only. It does not fix the separate v0.0.90 Enna / Scaevan Accessories shop-offer timeout; the user explicitly deferred that investigation.
- Branch: `beta/poetics-factory-v0.0.91`; Windows .NET 10 / Dalamud API 15 build and in-game validation pending.


### 2026-12-21 — v0.0.91 Moogle priority CI / release / plugin repository verification

- Final source / handoff commit before this verification entry: `fd57554a297d23c1b0301d384a0b0d552b1282ee`.
- Beta Actions run `50830537461`: **success** on the final mode implementation. Windows .NET 10 / Dalamud API 15 restore/build, package version verification, artifact upload and public Beta release all passed.
- Testing Actions run `50830537327`: **success** on the same source commit. Windows restore/build, assembly/manifest verification and Testing ZIP release passed.
- Public Beta release `beta-v0.0.91`: <https://github.com/sif941025/PoeticsFactory/releases/tag/beta-v0.0.91>; ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/beta-v0.0.91/poetics-factory-latest.zip> (188,035 bytes).
- Testing release `testing-v0.0.91`: <https://github.com/sif941025/PoeticsFactory/releases/tag/testing-v0.0.91>; ZIP <https://github.com/sif941025/PoeticsFactory/releases/download/testing-v0.0.91/poetics-factory-latest.zip> (187,650 bytes).
- `GuildhestLooper/main/pluginmaster.json` is at AssemblyVersion / TestingAssemblyVersion `0.0.91.0`; install/update/testing links point to the matching releases. Commit `24af0b1ca4c86d92af9aa73f5dafcae5e4b0661d`; mirror verification run `50830074552`: **success**.
- Detail page commit `a42d2f495df12ed51a6246a93ec5e7499367d75f`; homepage commit `ab644823e571bea34874925236511e9f9924c50f`. Final GitHub Pages deploy run `50830098402`: **success**.
- Final fetch verification confirms both release ZIPs exist, manifest version and download links match 0.0.91, and both site pages display 0.0.91 with Moogle priority feature text.
- Live-client validation is still pending. Test that enabling the toggle forces Party Duty Finder; a high Poetics balance does not trigger gear exchange; manual Gear / Exchange purchase actions are blocked; a previously paused exchange resumes Party Duty Finder; and disabling the mode restores the standard threshold / gear workflow. The separate Enna / Scaevan Accessories shop-offer issue was deliberately not modified in this release at the user's request.


### 2026-12-23 — v0.0.92 Enna vendor discovery fallback and automatic party resurrection acceptance

- Starting baseline: public Beta branch `beta/poetics-factory-v0.0.91`; new work branch: `beta/poetics-factory-v0.0.92`.
- User reported that the Lv.70 Scaevan gear exchange reached the teleport point but did not proceed to Enna. Inspection confirmed the built-in preset already contains Enna's primary Base ID 1019450, alternate Base ID 1036847, territory 635, map 366 and map position 13.9 / 11.6. Therefore the issue was not simply a missing vendor profile/location record.
- Added a conservative vendor-object recovery path: exact configured Base ID match remains primary; if neither ID is present, search visible EventNpc objects for an exact case-insensitive match to the configured vendor name. When used, log the actual Base ID, territory and player distance. This prevents an ID-variant mismatch from leaving the character waiting at the aetheryte without a route to the vendor. Live-client verification is still required.
- Added automatic resurrection acceptance for party-raised characters inside duties. The game condition `ConditionFlag.Unconscious` is used for the dead state (not a nonexistent `ConditionFlag.Dead`). While unconscious and bound by duty, the controller suspends all other automation. It checks the fully loaded native `SelectYesno` prompt and only dispatches the native Yes-button event if the prompt text contains a supported resurrection term. Return-to-start and all other prompts are ignored.
- Added persisted `AutoAcceptRaiseEnabled` configuration, enabled by default for existing and new users through schema version 14 migration, plus a Farming → Duty settings checkbox and status text.
- Version updated to 0.0.92 in the project, plugin manifest and documentation. No claim of successful build, release or in-game validation until GitHub Actions and live-client tests are checked.
