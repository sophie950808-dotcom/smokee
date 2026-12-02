# I4：GameScene 放入所有系統（A 接手 B 的任務）

> 日期：2026-12-02　負責：A（Claude Code 協助）　目標：12/03 檢核 2「整局可以從頭玩到尾」，不追求美觀。
> 工具：`Assets/_Project/Editor/I4SetupTools.cs` → Unity 選單 **Tools/Integration/Setup GameScene**
> 盤點依據：本機 `integration/I3` 的 GameScene（**含 I3 尚未 commit 的改動**）。

---

## 1. 盤點：GameScene 已經有的東西

### B 擺好的地點與標記
| 項目 | 場景物件 | 狀態 |
|---|---|---|
| 死巷與車庫 | `culdesac`、`GarageExit_Trigger`、`OpeningManager`、`SmokingNPC`（開場朋友）、`Passerby` | ✅ |
| 街道 | `culdesac` 底下的道路、地板 | ✅ |
| 故事地點 1–3 | `-- WORLD_LOCATIONS --/StoryLocation_1~3`（EventArea、吸菸者、3 個菸怪出生點） | 🟡 出生點疊在一起（I4 工具排開） |
| 吸菸室 | `-- WORLD_LOCATIONS --/SmokingRoom` | ✅ |
| 寶箱 | `第三階段/TreasureChest` | 🟡 可能浮空約 1.5 公尺（I4 工具貼地） |
| 吸菸 NPC 4 個位置 | `第三階段/StreetPoint_Dad、Grandpa、FriendA、FriendB`，4 位 NPC 已接好 | ✅ |
| BOSS | `第三階段/Boss`，`_groundPoint` → `BossGroundPoint` | ✅ |
| 教學發光位置、教學菸怪 | `I3_Tutorial/Tutorial_MoveTarget`、`Tutorial_Monster` | ✅ |
| 各階段菸怪 | `-- MonsterSpawner --`：第一階段 5、事件 3×3、空檔 2×2 | ✅ |
| 街上故事 NPC | `NPC_Boy / Girl / Grandma`（預設關閉） | ✅ |

### 管理器、玩家、UI、攝影機
| 項目 | 狀態 |
|---|---|
| `GameManager` 物件：GameManager、PhaseManager、TutorialManager、RefusalMonsterSpawner、DevOverlay、DevHotkeys | ✅ 各 1 個 |
| `RouteManager`、`StoryEventManager`（StoryEventDirector＋StoryTeleporter） | ✅ |
| Player（Prefab 裡沒有攝影機） | ✅ |
| Main Camera | ✅ 1 台（Tag MainCamera）、1 個 AudioListener |
| EventSystem（InputSystemUIInputModule） | ✅ 1 個 |
| C 的 UI：GameUI_Canvas 底下 8 個（背包、對話、要幫忙嗎、規則視窗、QTE 條、BOSS 血條、暴露警示、開場選擇）＋最上層 HUD、ResultScreen、MiniMap | ✅ |
| 暴露畫面效果 URP Volume | ✅ `ScreenEffectManager` 按 Play 時自己建立，不用另外放 |

### 其他確認
- **Build Profiles**：`MainMenu`（0）→ `GameScene`（1），都已勾選 → **不需要修改專案設定**。
- **devMode**：GameScene 已勾選。DevOverlay 預設隱藏、按 `` ` `` 切換。
- GameManager、RouteManager 的玩家欄位是空的，但程式會自動找，不用拖。

## 2. 還缺少／有問題的地方

| # | 項目 | 處理 |
|---|---|---|
| A | 第三階段玩家起始位置沒有標記（`Phase3StartPoint` 元件是 A19 才做；開發者按 2 時玩家留在原地） | 工具新增空物件 `Phase3_PlayerStart` |
| B | 三個故事地點的菸怪出生點疊在同一點 | 工具排成半徑 3 公尺三角形 |
| C | 寶箱父物件高 1.54，寶箱可能浮空 | 工具往下貼地 |
| D | DevHotkeys `_devMonsterPrefab` 空的（`\` 鍵無效） | 工具自動接 |
| E | `GarageExit_Trigger` 還掛著作廢的 `AlleyExitTrigger` | 工具移除 |
| F | DevOverlay 隱藏時右上角還有小框，與 HUD 重複 | DevOverlay.cs 新增 `_showCollapsedHint`，GameScene 取消勾選 |
| G | ⚠️ B 的 `StoryEventDirector` 一直讀 7、8、9 鍵（沒有 devMode 限制），與 A 的開發者鍵 7、8、9 撞鍵 | **展示時不要按 7、8、9**；檢核 2 後由 B 刪除（I3 #13） |
| H | 故事地點在街上（x 10–22），不是企劃書 9.1 的「地圖外圍」 | 能玩，美觀問題留給 B |

## 3. 擺放計畫（工具做的事）

1. **唯一性檢查**：管理器、攝影機、AudioListener、EventSystem、玩家、背包、C 的 11 個 UI、BOSS、寶箱。少了就補；多了只警告、不刪除。
2. **父物件**：`_Managers`（GameManager、RouteManager、EventSystem）、`_UI`（GameUI_Canvas、HUD、ResultScreen、MiniMap）。只搬「在最上層」的 A、C 物件，世界座標不變。**B 的物件不搬**；第三階段沿用 B 的 `第三階段` 群組。
3. **`第三階段/Phase3_PlayerStart`**：BOSS 地面點往「離開吸菸室」方向 8 公尺，射線貼地、面向 BOSS。找不到標記就放暫時位置並警告。
4. **引用**（只補空的，不覆蓋）：TutorialManager 三欄、RefusalMonsterSpawner 與 DevHotkeys 的菸怪 Prefab、Boss 地面點、4 位吸菸 NPC 的街上位置、MiniMap 吸菸室、StoryEventDirector／OpeningSequence 的玩家、SmokeMonsterSpawner 菸怪 Prefab；B 的其他空欄位只提醒。
5. **寶箱貼地**（離地 > 0.3 公尺才動）。
6. **故事出生點排開**（有兩點距離 < 1 公尺才動）。
7. **移除 `AlleyExitTrigger`**。
8. **devMode = 開**、DevOverlay `_startVisible = 關`、`_showCollapsedHint = 關`。
9. Console 印出「做了什麼」與「還需要手動處理的項目」。**不自動存檔**；整個工具可以 Ctrl+Z 一次復原；執行第二次不會重複產生物件。

## 4. 在 Unity 裡要做的步驟

1. **先備份**：GitHub Desktop 先把 I3 的改動 commit（還沒推也沒關係），I4 跑壞了才回得去。
2. 回到 Unity，等右下角編譯轉圈結束。打開 Console（Window → General → Console），按 **Clear**，確認**沒有紅字**。
3. Project 視窗雙擊 `Assets/_Project/Scenes/GameScene.unity` 開啟。
4. 上方選單 **Tools → Integration → Setup GameScene**，看到「I4 完成（還沒存檔）」按「好」。
5. Console 會有兩段白色 `[I4]` 訊息：
   - 「做了這些事」：確認內容合理。
   - 「還需要手動處理的項目」：逐項處理。黃色 `[I4]` 是警告，也照內容處理。
6. 手動確認位置（Hierarchy 點選物件 → Scene 視窗按 F 對焦）：
   - `第三階段/Phase3_PlayerStart` 在街上、沒卡在建築物裡
   - `第三階段/TreasureChest` 貼在地面上
   - `StoryLocation_1~3/Spawn_S*` 三個點沒卡在牆或吸菸者身上
   - 不合適就用 W（移動工具）直接拖
7. 這次**不需要手動拖任何 Inspector 欄位**（盤點時全部已接好，空的工具會補）。如果 Console 的清單有寫「請手動拖」，照它寫的欄位拖。
8. 按 **Ctrl+S** 存檔。再按 Clear，確認沒有紅字。
9. 按 Play 測試（見第 6 節）。
10. GitHub Desktop 檢查改動：`GameScene.unity`、`DevOverlay.cs`、`I4SetupTools.cs` 與它的 `.meta`、本文件 → commit。字型 `.asset` 的大量改動不要一起交（I3 #18）。

## 5. I4 完成後 B 需要知道的事

- GameScene 多了 `_Managers`、`_UI` 兩個父物件：GameManager、RouteManager、EventSystem、GameUI_Canvas、HUD、ResultScreen、MiniMap 搬進去了（位置不變）。B 的物件都沒搬。
- `第三階段` 底下多了 `Phase3_PlayerStart`（第三階段玩家起始位置）。A19 會在上面掛 `Phase3StartPoint`；B 可以自己調整位置。
- `TreasureChest` 可能往下移到地面。
- 三個故事地點的 `Spawn_S1~3_*` 原本疊在一起，已經排成三角形，B 可以再調整。
- `GarageExit_Trigger` 上的 `AlleyExitTrigger` 已經移除（B7、I3 #15）。
- 還沒做、仍歸 B：StoryEventDirector 的 7、8、9 鍵（I3 #13）、故事 NPC 直接讀 E 鍵與舊版 Input（I3 #10）、故事地點移到地圖外圍（企劃書 9.1）。

## 6. 測試步驟（按 Play 後）

| 步驟 | 應該看到 |
|---|---|
| 開場選「拒絕」 | 車庫門打開 → 任務提示「按 V 鍵切換視角」 |
| 教學 4 步 | V → 走到發光位置 → 走到小菸怪旁 → 左鍵打掉 → 第一階段開始，用時重新計算 |
| 第一階段 | 街上 5 隻菸怪，全打掉淨化 20% → 第一位 NPC 跑來 |
| 事件一～三 | 傳送 → 3 隻菸怪**分開出現** → 對話 → 得到貼片／口嚼錠（背包有）→ 傳回街道 → 40 秒空檔出現 2 隻菸怪 |
| 寶箱 | 拿到藏寶圖後，寶箱出現在吸菸室旁、**貼在地面**；淨化 ≥ 60% 才打得開 → 噴霧 |
| 第三階段 | 規則視窗 → BOSS 戰、血條在上方、QTE 條 → 打倒 → 結算 |
| 開發者鍵 | 畫面上**看不到**開發者小框；按 `` ` `` 才出現面板，再按一次隱藏。後段展示可用 F1／F3／F8／F11／2 等鍵（**不要按 7、8、9**） |
| 失敗 | 按 F9 扣血到 0 → 失敗結算 |

## 7. 已知限制與風險

- 我（AI）**沒辦法在 Unity 執行**，工具沒有實際跑過，請照第 4 節操作並看 Console。
- `Phase3_PlayerStart` 目前只是位置標記，開發者按 2 跳到第三階段時，玩家**還是留在原地**（A19 才會用到）。
- 寶箱貼地、起始位置貼地都是從上往下打射線找地面；如果上方有屋頂或招牌，可能會放到屋頂上 → 請看第 4 節第 6 步。
- 搬進 `_UI` 之後，舊的 I3 選單「I3 - GameScene 放入 C 的 UI」會找不到最上層的 GameUI_Canvas（只找最上層）。這個 I3 選單已經不需要了，I4 工具已經包含它的功能。同理，**不要再執行 I1 的「組裝 GameScene」**（`GameSceneSetupTools.cs`），它找不到最上層的 GameUI_Canvas 時會再建一個新的。
- B 的 7、8、9 鍵衝突沒有修（要改 B 的檔案）。

## 8. 交接摘要

- **做完**：I4 盤點；`I4SetupTools.cs`（Tools/Integration/Setup GameScene）；DevOverlay 新增「隱藏時不顯示小框」選項；本文件。
- **還剩**：A 在 Unity 執行工具、檢查位置、存檔、測試、commit；通知 B 第 5 節的改動。
- **下次從哪裡開始**：T2 全員測試；檢核 2 之後由 B 處理 I3 #10–#13；A19 在 `Phase3_PlayerStart` 掛上 `Phase3StartPoint`。
