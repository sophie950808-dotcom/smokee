# I5：第一波合併確認報告

> 日期：2026-12-12　負責：A（Claude Code 協助）　分支：`integration/I5`
> 範圍：A23–A29、B18–B24、C18–C26（序章、三段新故事、拒絕機制、快捷欄與動態提示）
> ⚠️ 本報告是「從程式與場景檔讀出來的結果」，AI 無法在 Unity 按 Play。標 ✅ 代表程式接得上，**不代表測試通過**，請用 `T3_TestPlan.md` 實際玩過確認。

---

## 1. 合併結果

| 分支 | 最後 commit | 狀態 |
|---|---|---|
| feature/A-core | e3fd1dd（與 develop 相同） | 已在 develop（PR #40） |
| feature/C-ui-quiz | ca5e54b 12/11 16:27 Shary042 | 已在 develop（PR #39） |
| feature/B-world | 8a3e84b 12/11 23:49 bellahu「b24」 | 已在 develop（PR #41） |

- fetch 後遠端沒有新 commit。`integration/I5` 原本就和 develop 相同（e3fd1dd），**沒有需要合併的東西，也沒有衝突**。
- Unity 開啟後 Console **沒有紅字**（A 確認）。

## 2. I5 修改清單

| 檔案 | 負責人 | 修改 |
|---|---|---|
| `ProjectSettings/VersionControlSettings.asset` | A | `Hidden Meta Files` → `Visible Meta Files`（B 在 PR #41 改成 Hidden；用 Git 需要 Visible） |
| `Scripts/Core/GameTypes.cs` | A | 刪除 `MonsterSize.Large`（沒有人使用；`SmokeMonster_Large.prefab` 存的值 1 會變成沒有名稱，但沒有場景使用該 Prefab、沒有程式讀取） |
| `Scripts/Core/PhaseManager.cs` | A | 第 9 行註解「40 秒空檔」改「空檔（A24 起 20 秒、清完提前）」，只改註解 |
| `docs/integration/I5_Report.md`、`I6_GameScene_B.md`、`T3_TestPlan.md` | A | 新增 |

**B、C 的檔案：I5 沒有修改任何一個。**

## 3. 本次決定（A，2026-12-12）

- 故事三**取消**「阿公身旁 3 隻菸怪」（故事三沒有菸怪；`ClearMonsters` 步驟保留在程式裡但三段故事都不用）。
- 故事三「轉小音量」照 B 的做法：**空白鍵抓時機的小遊戲**（`StoryStepType.VolumeMiniGame`），不是按 E。
- B 新增的步驟種類 `ApproachTarget`、`Notice`、`VolumeMiniGame` 寫進 INTERFACES 第 25 節。
- QTE 時間（Prefab 目前 3.5 秒，規格 2 秒）留到 A20（12/13 平衡）處理，次數已是 8 次。

## 4. 串接流程表

| 步驟 | 誰發事件 → 誰監聽／呼叫 | 狀態 |
|---|---|---|
| 序章 → 第一幕 → 開場選擇 | B `PrologueSequence`：NarrationUI 旁白 → `RouteManager.MarkPrologueSeen()` → ChoiceUI → `RouteManager.ChooseRoute` | ✅ 程式；⚠️ GameScene 還沒有 ChoiceUI／NarrationUI（I6），現在會退回舊 C2OpeningDialog |
| 接受路線 | `OnRouteChosen` → B `OpeningSequence` 三位路人隨機一位 → `NotifyOpeningFinished` → RouteManager 重新載入場景；`HasSeenPrologue` 讓序章不重播 | ✅ |
| 拒絕路線 | `OpeningSequence`：朋友點菸 → 煙化成 `TutorialManager.TutorialMonster` → 畫面變灰、字幕 → 車庫門 → `NotifyOpeningFinished` → PhaseManager `BeginTutorialPhase` | ✅ |
| 教學 → 第一階段 | `TutorialManager` → `PhaseManager.NotifyTutorialFinished` → `OnPhaseChanged(Phase1)` → B Spawner 生 5 隻 | ✅ |
| 第一階段 → 第二階段 | SmokeMonster 被打倒 → `GameManager.AddMonsterPurification(Phase1)`（40）→ `OnProgressChanged` → PhaseManager 達 200（**20%**）→ `EnterPhase2` → `OnStoryEventRequested(0)` → B `StoryEventDirector` | ✅（任務說明寫 40%，規格 DECISIONS 3.0-R7 為 200／1000 = 20%） |
| 故事一 → 貼片 | Director 跑 `Story1_BoyAndDad`：求救 → 選項（兩個都 Accept → `ReportEventAccepted(0)`）→ 傳送 → `MiniGameHost.Play(Coloring)` → 捏熄菸蒂 → 選項（Continue ×2）→ 爸爸走向吸菸室 → 交付 → `ItemRewards.Grant(貼片)` → C `ItemAcquiredUI` 關掉 → 回街道 → `ReportEventCompleted(0)`（+100） | ✅ 程式；⚠️ GameScene 沒有 MiniGameHost（I6） |
| 空檔 20 秒 | `StartEventGap` → `OnEventGapStarted` → B Spawner 生 2 隻（`EventGap`，各 25）→ 清完 `NotifyEventGapMonstersCleared` 提前；或 20 秒到 → 下一段故事 | ✅ 三個場景都是 20 秒 |
| 故事二 → 口嚼錠 | 選項 Accept → 傳送 → 和朋友對話 → WordRebuild → 按 E 就診紀錄（`MedicalRecordUI`）→ 朋友 A 走向吸菸室 → 交付口嚼錠 → `ReportEventCompleted(1)` | ✅ |
| 拒絕（故事二、三） | 選項 Refuse → `ReportHelpRefused` → `OnHelpRefusedChanged` → A `RefusalMonsterSpawner` 補生菸怪（`Group = Refusal`，0 點）、`ExposureSystem` 全城每秒 +2；`OnRefusalNpcLine` → B 播台詞 → `NotifyRefusalNpcLineFinished` → 警告；NPC 跟隨；回頭按 E 重問 → Accept 結束拒絕 | ✅ |
| 故事三 → 藏寶圖 | 選項 → 傳送 → PhotoAlbum → 走近阿公 → 字幕 → 調音量（空白鍵）→ AlbumFlip（自動）→ 阿公走向巷口 → 老奶奶交付 → B 的提示視窗（Notice）→ `ReportEventCompleted(2)` → `GrantTreasureMap` → `OnTreasureMapObtained` → 寶箱出現 | ✅；Notice 是 B 的暫代畫面（OnGUI），不是 C 的道具取得畫面 |
| 寶箱 → 第三階段 | E → < 60% 只提示；≥ 60% → `Grant(噴霧, 關掉後)` → `EnterPhase3` → `OnBossIntroRequested`（沒人監聽 → 自動跳過）→ `OnBossFightStarted` → C `HotbarUI` 滑入、`BossHintDirector` 開戰提示 | ⚠️ **GameScene 沒有 BossHintDirector**（場景與所有 Prefab 都沒有）→ 動態提示不會出現（I6） |
| BOSS 戰 | 數字鍵：`PlayerEffects.OnItemHotkeyPressed` → C `Inventory` ✅；打擊回饋：`PlayerAttack` 自動加 `HitFeedback`、`HitReaction`，`CameraShake` 自動掛主攝影機 ✅；飄字：C `CombatTextUI` 聽 `OnPurificationAdded`、`OnBossDamaged` ✅ | 程式 ✅；C 的 Prefab 不在場景（I6） |
| 中斷狀態 | DialogueUI（`SetTimerPaused`，等同 `SetInterrupted`）、ChoiceUI／NarrationUI／ItemAcquiredUI／MedicalRecordUI（`CModalUI`）、MiniGameHost、StoryTeleporter、PrologueSequence、調音量小遊戲都會申請中斷 | ✅ |
| 淨化點數 | 第一階段 5×40 ＋ 空檔 4×25 ＋ 故事 3×100 = 600（60%）；拒絕菸怪 0；故事三沒有菸怪 | ✅ |

**B 用反射呼叫 C 的方法**（編譯器不會檢查）：`ChoiceUI.Show(string, IReadOnlyList<string>, Action<int>)`、`NarrationUI.Show(NarrationData, Action)` 與 `Show(IReadOnlyList<string>, NarrationStyle, Action)`、`MiniGameHost.Play(MiniGameType, Action)`、`MedicalRecordUI.Show(MedicalRecordData, Action)`、`NpcStatusIcon.SetState(NpcIconState)` —— **逐一比對參數，全部一致**。之後 C 改這些方法的參數，B 那邊不會出紅字但會默默退回暫代畫面，改之前要先通知 B。

### 沒有人監聽的事件（目前正常，記錄用）
`OnBossIntroRequested`（B16 登場動畫）、`OnEndingRequested`（結局動畫）、`OnPurificationMilestone`、`OnEventGapEnded`、`OnTutorialFinished` 等。前兩個沒人監聽時 A 會自動跳過，不會卡關。

## 5. 發現的問題

| # | 問題 | 誰 | 建議 |
|---|---|---|---|
| 1 | `StoryEventDirector.Update`（第 1333 行）按 **7／8／9 直接觸發故事，沒有判斷 devMode**，正式版玩家按到會跳關；而且 A 的 DevHotkeys 在 devMode 下也用 7／8（模擬道具鍵 2／3）和 9（開始 BOSS 戰），**同一個鍵會同時觸發兩邊** | B | 加上 `GameManager` devMode 判斷，並改用不衝突的鍵（例如 Shift＋7／8／9），或請 A 統一放進 DevHotkeys |
| 2 | 拒絕／接受時的正式流程裡呼叫 `PhaseManager.DevSetRefusal`（開發者用方法）當保險 | B | 正常流程不會走到（只在跳關測試時），I7 前確認可以拿掉 |
| 3 | `BossVisualFeedback` 起飛／降落 Toast 和 A29 動態提示重複 | B | 決定是否移除 Toast |
| 4 | `PrologueSequence` 保留 C2OpeningDialog 備援 → C 刪掉 C2OpeningDialog 會紅字 | B → C | B 先拿掉備援，C 再刪 |
| 5 | B 在 PR #41 改了 `ProjectSettings/VersionControlSettings.asset`（只有 A 能改）與 C 的 4 個字型 SDF 檔（約 1.8 萬行被清空，推測是 TMP 動態圖集自動清空） | B、C | B 不要再提交 ProjectSettings；C 確認中文字顯示正常 |
| 6 | C23 未完成：`RulesIntroWindow`、`C12BossUITest`、`C13MiniMapTest`、`C12BossUISetup` 還在 | C | 刪除（之後 A 再刪 PhaseManager 的 Obsolete 成員） |
| 7 | `HelpPromptUI` 不再使用（只剩 C 的測試檔引用） | C | I6 拿出 GameScene 後由 C 刪除 |
| 8 | QTE 時間 3.5 秒（規格 2 秒） | A | A20 處理 |

## 6. 3.0 舊東西檢查

| 項目 | 結果 |
|---|---|
| RulesIntroWindow | 只剩 C 的檔案在用（見問題 6）；GameScene 仍放著 `RulesIntroWindow.prefab` |
| A15 煙霧擴大 | 沒有人使用，倍率固定 1 |
| NpcFollowGuide | 不存在 ✅ |
| 故事一、二菸怪 | 兩段故事資料沒有 ClearMonsters ✅ |
| 空檔 40 秒 | GameScene、TestScene_A、TestScene_C 都是 20 ✅ |
| QTE 次數 | 4 個 SmokerNPC Prefab 都是 8 ✅（時間見問題 8） |
| 故事一選項 B | Outcome = Accept，不觸發拒絕 ✅ |

## 7. [Obsolete] 一覽

| 成員 | 使用者 | 處理 |
|---|---|---|
| `PhaseManager.OnRulesIntroRequested`、`NotifyRulesIntroClosed` | C `RulesIntroWindow`、`C13MiniMapTest` | C 刪檔後 A 刪 |
| `RouteManager.NotifyPlayerLeftAlley` | A `AlleyExitTrigger`（GameScene 已經沒有掛） | I7 A 一起刪 |
| `GameManager.RemainingTime`、`AddPurificationProgress`；`PhaseManager.GetMonsterUnits(group, index)`、`RefusalSmokeMultiplier`；`SmokeSource.RefusalMultiplier`、`SetRefusalState(bool, float)` | 沒有人 | I7 A 刪 |
| `SmokeMonster` 2 個舊成員 | 沒有人 | I7 前 B 刪 |
| `MonsterSize.Large` | 沒有人 | ✅ I5 已刪 |

## 8. 群組訊息草稿

> 【I5 完成】三條分支都已在 develop，`integration/I5` 編譯沒有紅字。I5 只改了 A 的檔案，B、C 的檔案都沒動。
>
> **@B**
> 1. `StoryEventDirector` 的 7／8／9 跳關鍵沒有判斷 devMode，而且跟 A 的開發者鍵 7／8／9 撞鍵，請改成只在 devMode 有效、換成不衝突的鍵。
> 2. 請不要再提交 `ProjectSettings/`（A 已把 Version Control 改回 Visible Meta Files，拉下來後請確認 Unity 裡也是 Visible）。
> 3. 故事三：A 確定**取消阿公身旁 3 隻菸怪**，調音量照你的空白鍵做法。
> 4. `PrologueSequence` 的 C2OpeningDialog 備援請拿掉（C 才能刪）；`BossVisualFeedback` 的起飛／降落 Toast 和動態提示重複，看要不要拿掉。
> 5. I6 清單在 `docs/integration/I6_GameScene_B.md`。
>
> **@C**
> 1. C23 還沒刪：`RulesIntroWindow`、`C12BossUITest`、`C13MiniMapTest`、`Editor/C12BossUISetup`（在 Unity Project 視窗刪，.meta 一起）。
> 2. B 拿掉備援後，刪 `C2OpeningDialog`、`C2OpeningDialogPreview`；`HelpPromptUI` 也可以刪了。
> 3. 字型 SDF 被 B 的 commit 清空了很多行，請開 Unity 確認中文都正常顯示。
> 4. 提醒：B 是用名稱呼叫 ChoiceUI／NarrationUI／MiniGameHost／MedicalRecordUI／NpcStatusIcon 的方法，改參數前先通知 B。
>
> **全員**：I6 放好後照 `docs/integration/T3_TestPlan.md` 玩一次。
