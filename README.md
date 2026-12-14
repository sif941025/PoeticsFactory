<p align="center"><img src="https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/docs/assets/sif-shifts-logo.webp" width="120" alt="SIF Shifts logo"></p>

<p align="center"><strong>SIF SHIFTS · FFXIV DALAMUD PLUGINS</strong></p>

# Poetics Factory

A Dalamud plugin for the **The Porta Decumana** Poetics farming workflow, supporting Party Duty Finder and NPC Duty Support.

**Current testing build:** `v0.0.13` · **Dalamud API:** 15 · **Target framework:** `net10.0-windows`

**Plugin collection:** [SIF Shifts website](https://sif941025.github.io/GuildhestLooper/) · [Guildhest Looper source](https://github.com/sif941025/GuildhestLooper) · [Poetics Factory product page](https://sif941025.github.io/GuildhestLooper/poetics-factory/)

> Third-party community plugin; not affiliated with Square Enix. Automated gameplay may be subject to the game's rules and plugin policies. Use at your own discretion.

## Plugin overview

| Plugin | Purpose | Current channel |
|---|---|---|
| [Guildhest Looper](https://github.com/sif941025/GuildhestLooper) | Repeated Under the Armor guildhest runs | Stable `v1.2.12` |
| **Poetics Factory** | The Porta Decumana Poetics farming workflow | Testing `v0.0.12` |

## Features

- Runs The Porta Decumana through Party Duty Finder or NPC Duty Support.
- Displays the live Allagan Tomestone of Poetics balance.
- Provides farming thresholds, reserve settings and gear-strategy options.
- Records NPC exchange vendors by territory and NPC Base ID, including a player-captured approach waypoint.
- Saves multiple item targets per vendor profile and calculates missing quantities from inventory, including equipped and armory gear.
- Estimates the currency required for missing quantities and supports manual VNAV navigation to the saved waypoint.
- Uses cutscene-aware VNAV approach and hands movement back to BossMod.
- Supports role-based commendation in Party mode.
- Supports optional NightmareXIV Stylist gearset refresh.
- Provides `/pf`, `/pf status`, `/pf start npc`, `/pf start party` and `/pf stop`.

## Requirements

- Final Fantasy XIV with Dalamud enabled.
- Dalamud API 15 compatible environment.
- Original BossMod/VBM.
- vnavmesh.
- TextAdvance with its external-control IPC available.
- NightmareXIV Stylist is optional.

Plugins must be enabled and loaded; merely installed is not sufficient.

## Install in Dalamud (shared custom repository)

Repository URL:

`https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json`

1. In FFXIV, open Dalamud settings with `/xlsettings`.
2. Open the **Experimental** tab.
3. Paste the repository URL into **Custom Plugin Repositories** and save.
4. Open `/xlplugins`, search for **Poetics Factory**, and enable testing builds if prompted.

Both SIF Shifts plugins use the same custom repository URL.

## Commands

| Command | Action |
|---|---|
| `/pf` | Open the plugin window |
| `/pf status` | Show Poetics and dependency status |
| `/pf start npc` | Start the NPC Duty Support loop |
| `/pf start party` | Start the Party Duty Finder loop |
| `/pf stop` | Stop the active loop |

## Runtime integrations

- **BossMod/VBM** — combat autorotation and AI.
- **vnavmesh** — navigation service.
- **TextAdvance** — external-control IPC temporarily enables dialogue skipping and cutscene skip confirmation while the farming loop is active, then releases control. Other settings remain user-configured.
- **NightmareXIV Stylist** — optional gearset refresh. It only refreshes using items already available to the character.
- **AutoDuty** — not a dependency.

## Limitations and testing status

- Does not yet open vendor exchange windows, select offers, confirm purchases or spend currency automatically.
- Built-in tomestone-vendor catalogs and gear-slot/job upgrade recommendations are not implemented yet.
- Stylist does not purchase missing items.
- CI build/package success is not the same as live-client validation. Duty registration, cutscene detection, VNAV-to-BossMod hand-off, TextAdvance control ownership and Stylist hand-off still require in-game testing.

## Build from source

Requirements: Windows, .NET 10 SDK and Dalamud SDK 15 development libraries.

```powershell
dotnet restore PoeticsFactory.csproj
dotnet build PoeticsFactory.csproj -c Release
```

The GitHub Actions workflow builds the plugin, verifies the DLL/manifest version match and publishes a testing release.

## Version history

See [CHANGELOG.md](CHANGELOG.md) and [GitHub Releases](https://github.com/sif941025/PoeticsFactory/releases).

## License

[MIT License](LICENSE)

---

## 繁體中文

Poetics Factory 是一款用於 **終末神殿（The Porta Decumana）** 詩學農場流程的 Dalamud 插件，支援玩家隊伍 Duty Finder 與 NPC Duty Support。

**目前測試版本：** `v0.0.12` · **Dalamud API：** 15 · **目標框架：** `net10.0-windows`

### 功能

- 透過 Party Duty Finder 或 NPC Duty Support 執行終末神殿。
- 顯示即時詩學點數。
- 提供農場門檻、保留數量與裝備策略設定。
- 支援過場判斷、VNAV 接近 Boss，再交由 BossMod 接手移動。
- Party 模式支援職能推薦。
- 可選擇整合 NightmareXIV Stylist 更新裝備套裝。
- 提供 `/pf`、`/pf status`、`/pf start npc`、`/pf start party`、`/pf stop` 指令。

### 相依插件

- **BossMod/VBM**：戰鬥循環與 AI。
- **vnavmesh**：尋路服務。
- **TextAdvance**：透過 External Control IPC，在農場流程執行期間暫時啟用對話跳過與過場確認，停止後釋放控制權；其他設定仍由使用者自行管理。
- **NightmareXIV Stylist**：選用的裝備套裝更新功能。
- **AutoDuty**：不是必要相依插件。

### 目前已實作的兌換功能

- 可從目前鎖定的 Event NPC 建立兌換設定檔，記錄 Territory、NPC Base ID、NPC 位置與玩家接近點。
- 每個設定檔可加入多筆商品 ID、目標持有數量、貨幣 Item ID 及單件成本。
- 掃描背包、已裝備與 Armory 中的持有量，計算缺少數量與預估貨幣需求。
- 可手動使用 VNAV 前往已記錄的接近點；不會自動互動或購買。

### 目前限制

- 尚未實作自動開啟商人兌換視窗、選擇商品、確認購買或花費貨幣。
- 尚未完成內建詩學商人商品資料庫，以及依職業／裝備欄位判斷升級的功能。
- Stylist 不會購買角色尚未持有的物品。
- CI 編譯與封裝成功不代表遊戲內測試完成；副本登記、過場偵測、VNAV／BossMod 交接、TextAdvance 控制權及 Stylist 整合仍需實測。

### 安裝

兩個 SIF Shifts 插件共用同一個 Dalamud 自訂插件來源：

`https://raw.githubusercontent.com/sif941025/GuildhestLooper/main/pluginmaster.json`

在遊戲內輸入 `/xlsettings`，進入 Experimental，將網址加入 Custom Plugin Repositories 並儲存；接著輸入 `/xlplugins` 搜尋 Poetics Factory。若需要測試版本，請啟用 Testing Builds。

### 編譯

在 Windows 安裝 .NET 10 SDK 與 Dalamud SDK 15，於專案目錄執行：

```powershell
dotnet restore PoeticsFactory.csproj
dotnet build PoeticsFactory.csproj -c Release
```

### 授權

本專案採用 [MIT License](LICENSE)。
