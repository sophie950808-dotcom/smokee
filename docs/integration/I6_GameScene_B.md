# I6：第一波新 Prefab 放進 GameScene（給 B）

> 日期：2026-12-12　整理：A（Claude Code 協助）　執行：B（GameScene 負責人）
> 前置：`integration/I5` 合併回 develop 後，B 從 develop 拉最新版再開始。
> 盤點依據：`integration/I5` 的 `Assets/_Project/Scenes/GameScene.unity`（從場景檔讀出，B 打開場景後若看到不一樣，以 Unity 為準並告訴 A）。

---

## 0. GameScene 目前已經有的（不用動）

- `GameManager` 物件：GameManager、PhaseManager、TutorialManager、RefusalMonsterSpawner、DevHotkeys、DevOverlay；devMode 已勾選
- `RouteManager`、`PrologueSequence`、`OpeningSequence`、`GarageExitTrigger`
- `StoryEventManager`：StoryEventDirector（三份故事資料 `Story1/2/3_*.asset` 都已接上）、StoryTeleporter
- `StoryLocation_1／2／3`（StoryLocationController）、`NPC_Boy／NPC_Girl／NPC_Grandma`
- 吸菸 NPC 4 位、Boss、TreasureChest、SmokeMonsterSpawner、`PlayAreaWalls`（**不要改名**，BOSS 用它決定飛行範圍）
- C 的舊 UI：HUD、DialogueUI、InventoryUI、QteBarUI、BossHealthBar、ExposureWarningText、MiniMap、ResultScreen
- 故事步驟需要的 `StoryActorMarker`：**不用手動放**，Director 和 StoryLocationController 按 Play 時會自動掛在 NPC 身上（Id：`Story1_Boy`、`Story1_Dad`、`Story2_Girl`、`Story2_Friends`、`Story3_Grandma`、`Story3_Grandpa`）

## 1. 要放進去的東西

| # | 放什麼 | 放在哪裡 | Inspector 要設定的 | 沒放會怎樣 |
|---|---|---|---|---|
| 1 | `Prefabs/C1826/Interfaces.prefab`（C：ChoiceUI、NarrationUI、ItemAcquiredUI、MedicalRecordUI、HotbarUI、DynamicHintUI、NearbySmokerUI、CombatTextUI） | Hierarchy 最上層（場景根目錄），名稱保持 `Interfaces`。**不要**放進 `GameUI_Canvas` 裡面（它會自己建立 Canvas） | `HotbarUI` → **Legacy View** 拖場景裡的 `InventoryUI` 物件（快捷欄出現時用來隱藏舊背包）。其他欄位不用拖，程式會自己找 | 序章、開場、故事選項會退回舊視窗或 B 的暫代畫面；沒有道具取得畫面、就診紀錄、快捷欄、動態提示、飄字 |
| 2 | `Prefabs/C1826/MiniGameHost.prefab`（C：塗色、文字重組、相簿、翻頁） | 場景根目錄 | 不用拖（程式會自己找 GameManager、PlayerController） | 小互動退回 B 的暫代視窗 |
| 3 | `Prefabs/C1826/NpcStatusIcon.prefab`（C24 頭上圖示）×3 | 分別拖進 `NPC_Boy`、`NPC_Girl`、`NPC_Grandma` 底下當**子物件**，位置 (0, 0, 0) 即可（圖示自己會往上偏移） | 不用設定 | NPC 頭上沒有求救／獎勵圖示（流程不會卡） |
| 4 | `BossHintDirector` 元件（A29，A 的腳本） | 選 `GameManager` 物件 → Add Component → `BossHintDirector`（每個場景只能一個） | 全部用預設值；`Player Health` 留空（程式會自己找） | 第三階段完全沒有動態提示 |

## 2. 要從 GameScene 拿掉的舊 Prefab

> 先確認上面第 1 項放好了，再拿掉，否則開場選擇會沒有畫面。

| 物件 | 原因 |
|---|---|
| `GameUI_Canvas` 底下的 `RulesIntroWindow` | 3.0 取消規則視窗（C23 會刪腳本，場景先拿掉才不會變 Missing） |
| `GameUI_Canvas` 底下的 `C2OpeningDialog` | 改用 ChoiceUI。**B 也要拿掉 `PrologueSequence` 的 `_fallbackOpeningDialog` 備援**，C 才能刪腳本 |
| `GameUI_Canvas` 底下的 `HelpPromptUI` | 故事改用 ChoiceUI，已沒有程式使用 |

刪除方式：Hierarchy 選取 → 右鍵 Delete（只刪場景裡的物件，**不要**刪 Project 視窗的 Prefab 檔，那是 C 的工作）。

## 3. 參數確認（看一眼就好，不用改）

| 物件 | 欄位 | 應該是 |
|---|---|---|
| GameManager 物件的 PhaseManager | Story Gap Seconds | 20 |
| GameManager 物件的 PhaseManager | Phase 1 Target Units | 200 |
| 4 位吸菸 NPC（Prefab） | Qte Required Presses | 8（Qte Duration 3.5 秒先不動，A20 調整） |
| GameManager | Dev Mode | 勾選（測試期間保持勾選；正式版什麼時候關掉由 A 決定） |

## 4. 程式要改的（B 的腳本，I6 一起做）

1. `StoryEventDirector.Update()` 的 7／8／9 跳關鍵：加上 `GameManager.Instance != null && GameManager.Instance.DevMode` 判斷，並改成不跟 A 的 DevHotkeys 衝突的鍵（A 已用 1–0、F1–F11、G、H、I、J、K、L、O、P、U、Y、`-`、`[`、`]`、`\`）。建議 Shift＋7／8／9。
2. `PrologueSequence`：拿掉 C2OpeningDialog 備援欄位與程式（第 122–142、571–578 行附近）。

改完先在 Unity 確認 Console 沒有紅字再 commit。

## 5. 放好之後的快速檢查（按 Play）

1. 序章旁白是 C 的全螢幕旁白（不是舊對話框），選項是 C 的 ChoiceUI。
2. 按 F6（拒絕香菸）→ F7 → F1 → 按 F2 五次 → NPC_Boy 頭上出現求救圖示。
3. 對 NPC_Boy 按 E → 選項畫面 → 傳送 → 塗色小互動出現。
4. Shift＋2 進第三階段 → 快捷欄從下方滑入、上方出現開戰提示（BossHintDirector）。
5. Console 沒有「找不到 ChoiceUI／MiniGameHost」之類的黃字。

做完請在群組回報，並把 Console 的黃字截圖給 A。
