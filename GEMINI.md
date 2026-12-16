# GEMINI.md — 組員 B 專用（Antigravity）

> 這份只給 B 的 Antigravity 使用。請同時遵守 `AGENTS.md` 的全部規則。
> 本專案的 `CLAUDE.md` 是組員 A 的身分檔，**與你無關，請忽略**。

## 你的使用者
- **組員 B**，負責場景、菸怪、開場演出、NPC 故事事件、BOSS 外觀與特效、過場動畫、暴露畫面效果
- 遊戲名稱《菸菸一熄》；企劃書是 **`docs/GDD_3.0.pdf`**（舊的 GDD_v3.1 已作廢），規格以 `docs/DECISIONS.md` 為準（3.0：序章、故事完成制、小遊戲、拒絕只在故事二三、取消規則視窗）
- B 是程式、Git 與 vibecoding 的初學者，請用繁體中文、一步一步說明
- **任何改動前都要先說明會改什麼、會有什麼結果，等 B 同意才執行**（見 AGENTS.md 第一節）

## B 負責的範圍
- `Assets/_Project/Scripts/Monsters/`（但 `SmokeSource.cs` 是 A 的，只能使用、不能改）
- `Assets/_Project/Scripts/Opening/`、`Scripts/NPC/`（故事事件）、`Scripts/VFX/`（含 BOSS 外觀特效）、🆕`Scripts/Ambient/`（環境對話）
- BOSS 的**戰鬥邏輯**（血量、回血、攻擊判定）在 `Scripts/Boss/`，是 A 的；B 只負責外觀、動畫、特效，依 A 提供的事件播放
- **`GameScene.unity` 只有 B 可以修改**；A、C 會把做好的 Prefab 交給 B 放進場景
- 測試場景：`TestScene_B.unity`

## 🆕 3.0（第三次檢核）B 要看的介面（A22，2026-12-07）— 先讀這段
**這段和下面 2.x 的舊說明衝突時，以這段與 INTERFACES 3.0 為準。**
- **INTERFACES 必看**：第 23 節（中斷狀態與 key）、24（序章：`RouteManager.HasSeenPrologue`／`MarkPrologueSeen()`）、**25（故事步驟序列，✅I5 已依 B 的實作定案）**、**26（拒絕機制分工）**、27（`PlayerAttack.OnHitResolved`、`CameraShake.Shake`；✅A28 已開始觸發，GameScene 不用改）、30（環境對話、B 的類別 3.0 變動）、31（三條流程）；參考 4（PhaseManager 3.0 改變）、12（`ItemRewards.Grant(type, onClosed)`）、20（舊介面表）
- **B 要和 A 確認的**（✅I5 已定案）：① 故事步驟序列（第 25 節的 `StoryEventData`／`StoryStep`／`StoryStepType`／`StoryChoiceOption`）② 拒絕機制分工（第 26 節：生成在 A，「打不動」回饋、淡出外觀、NPC 台詞與跟隨、場景設定在 B）
- 規則（DECISIONS 3.0）：拒絕只在故事二、三；故事一選項 B 只改台詞（兩個選項都呼叫 `ReportEventAccepted(0)`）；故事二淡入淡出傳送；空檔 20 秒、空檔 2 隻清完呼叫 `PhaseManager.NotifyEventGapMonstersCleared()` 提前（拒絕補生成的不算）；故事一、二沒有菸怪；故事三 3 隻 `MonsterGroup.StoryEvent`（淨化 0）；取消規則介紹視窗
- 序章、第一幕期間：`GameManager.SetInterrupted("Prologue", true)`、`PlayerController.SetControlLock("Prologue", true)`；看過序章後「重新開始」、接受路線暈倒都直接跳到選擇
- 🆕A23 中斷狀態（INTERFACES 第 23 節）：過場物件可以掛 `InterruptWhileActive`（啟用就中斷、停用就解除）；傳送這種「協程裡某幾秒」的請直接呼叫 `SetInterrupted("Teleport", true／false)`（**StoryTeleporter 目前還沒申請，請補上**）。環境對話（B25）監聽 `GameManager.OnInterruptChanged(bool)`、讀 `IsInterrupted`。解除沒申請過的 key、同一個 key 中斷超過 60 秒，Console 會跳黃字
- 選擇、旁白、小遊戲、就診紀錄、道具取得畫面都用 **C 的 UI**（ChoiceUI、NarrationUI、MiniGameHost、MedicalRecordUI；給道具用 `ItemRewards.Grant(type, onClosed)`）。C 的類別還沒合併前不要直接呼叫，先等 C 交空殼或用 INTERFACES 的名稱寫好、等合併後再編譯
- 🆕A24 **菸怪改類別制（A 已代改 B 的 `SmokeMonster.cs`、`SmokeMonsterSpawner.cs`，經 A 同意，請 B 拉下來確認）**：`SmokeMonster` 有 `MonsterGroup Group`（Inspector 欄位 `group`，預設 `Tutorial` = 0 分），被打倒時呼叫 `GameManager.Instance.AddMonsterPurification(Group)`，**點數由 GameManager 依類別決定**（教學 0、第一階段 40、空檔 25、故事 0、拒絕補生成 0）。生成器只設定 `Group`，不要再寫點數；`PurificationUnits`、`ProgressValue` 已標 Obsolete。空檔：聽 `PhaseManager.OnEventGapStarted(gapIndex)` 生成 2 隻 `EventGap`，這 2 隻都打倒 → `NotifyEventGapMonstersCleared()`（已實作）。故事完成：傳送回街道後呼叫一次 `PhaseManager.ReportEventCompleted(n)`（A 加 100，重複呼叫會被忽略）。B20 請移除故事一、二的菸怪配置（`story1SpawnPoints`、`story2SpawnPoints` 與 Director 的 `SpawnStoryMonsters` 呼叫）；故事三 3 隻用 `StoryEvent`
- `BossVisualFeedback` 自己跳的階段 Toast 改由 A 的 BossHintDirector 負責（I5 時確認刪除）。A29 已完成：「大煙怪落地了！」「煙霧來源已切斷！」由 BossHintDirector 送給 C 的 DynamicHintUI；**GameScene 的 GameManager 物件要掛 BossHintDirector**（場景是 B 的，I5 時一起處理）
- 標記 `[Obsolete]` 的東西（黃色警告）**不要自己刪**，等各自的刪除任務
- 🆕**I5（2026-12-12）給 B 的事項**（詳見 `docs/integration/I5_Report.md`、`I6_GameScene_B.md`）：
  - 故事三**取消阿公身旁 3 隻菸怪**（DECISIONS 3.0-D33）；「轉小音量」照 B 的空白鍵小遊戲（3.0-D34）；B 新增的 `ApproachTarget`、`Notice`、`VolumeMiniGame` 已寫進 INTERFACES 第 25 節
  - ✅（A21，A 代改）`StoryEventDirector.Update()` 的 7／8／9 跳關鍵已刪除，正式流程裡的 `DevSetRefusal` 保險也拿掉了；跳關改用 A 的 DevHotkeys **Shift＋7／8／9**（`PhaseManager.DevJumpToStory`，走正式流程）。**請 B 先拉 develop 再改 StoryEventDirector**，不要把這兩段加回去
  - **不要提交 `ProjectSettings/`**（只有 A 能改；I5 已把 Version Control 改回 `Visible Meta Files`）
  - ✅（A21，A 代改）`PrologueSequence` 的 C2OpeningDialog 備援已拿掉，開場選項只用 C 的 ChoiceUI；C2OpeningDialog、RulesIntroWindow、HelpPromptUI 由 A 的選單 `Tools/Smokee/A21 - 清理舊 UI` 刪除（GameScene 裡的舊物件也一起拿掉）。**請 B 先拉 develop 再改 GameScene**；✅（A21，A 代改）`BossVisualFeedback` 起飛／降落／最終局面 Toast 已刪除（照企劃書 8.3），只保留投影光圈；**不要加回去**。GameScene 的動態提示由 A 的選單 `Tools/Smokee/A21 - GameScene 放入動態提示` 放入 Interfaces＋BossHintDirector
  - B 用反射呼叫 C 的 UI（INTERFACES 第 25 節 d0），C 改參數時不會紅字、只會退回暫代畫面
- 🆕**A19（2026-12-15）從第三階段重新挑戰已完成**（INTERFACES 第 22 節）：重新挑戰 = **重新載入 GameScene**，直接從第三階段起點開始（開場、序章照 B 現在的寫法看 `Phase3Checkpoint.IsRetryPending` 跳過，**B 已完成，不用改**）。B 要做的：
  - **在 GameScene 放一個空物件，掛上 A 的 `Phase3StartPoint`**（建議放在吸菸室旁的寶箱附近，物件的 Z 軸方向 = 玩家面向，Scene 視窗會畫橘色圓圈與箭頭）；場景裡只放一個。沒有放時玩家會留在車庫出生點
  - 在 GameScene 實測：結算後重新挑戰（開發者模式按 M 失敗、再按 R），確認故事 NPC、第一階段／空檔菸怪不會出現
  - B16 登場動畫：重新挑戰時會重播、玩家可以按左鍵跳過（`OnBossIntroSkipped`，見 INTERFACES 第 4 節）；BOSS 外觀、特效不用寫重設（場景是新的）
- 🆕**ANI01–04（2026-12-15）玩家動畫：A 代改了 B 的 3 個檔案（經 A 同意，請 B 先拉 develop 再改這幾個檔案）**（INTERFACES 第 33 節、DECISIONS 3.0-D43、D44）：
  - `OpeningSequence.cs`：接受路線兩個玩家倒地的地方先呼叫 `PlayerAnimationDriver.TryPlayFaint(player)`，回傳 true（玩家有模型）時不再旋轉玩家物件。**不要把旋轉改回無條件執行**
  - `StoryLocationController.cs`：新增 `static event Action<Transform> OnPlayerSnuff` 與 `PlaySceneAction("PlayerSnuff")`（停煙、香菸掉落、吸菸者不走開）。其他 actionId 照舊
  - `Story1_BoyAndDad.asset`：故事一改成玩家捏熄（走近爸爸 → 爸爸台詞 → 按 E 捏熄 → 捏熄演出 → 遞畫台詞）。**不要重跑 B21 故事一選單**（會蓋掉這次修改與之前手動改的內容）
  - 玩家動畫只看玩家自己的模型；B 換 NPC 正式模型不影響玩家動畫
- 🆕**V05／V07／V11／V12（2026-12-16）淨化特效由 A 製作**（INTERFACES 第 34 節、DECISIONS 3.0-D45～D50）。B 要做的：
  - ✅**A 已代改（經 A 同意，2026-12-16）**：`ItemVfxFeedback.cs` 的噴霧光束與命中光球（`SprayBeamRoutine`、`HandleSprayFired`）已刪除，改由 A 的 V11 播放。**請 B 先拉 develop 再改這個檔案**
  - ✅貼片綠球（`PatchHealRoutine`）也已由 A 代改刪除，改由 A 的 V12 播放；提示文字（Toast）、第三階段準星保留（口嚼錠波紋見下方 V13，已刪除）
  - 新手教學發光改成 A 的 V07：`TutorialMarkerVisual.prefab`（黃色圓柱）已在 A 的 `TutorialMarker.prefab` 裡關掉，**B 不用再做教學發光**，`TutorialMarkerVisual.prefab` 可以留著不用
  - B27（`HitVfxSpawner`）、V04、V06 不用改；打中時 A 的 V05 是很小的白綠閃光，和 B 的灰白煙霧一起出現，請在 GameScene 看一下會不會太亂
  - GameScene 不用改：Player 的 Prefab 已加上 A 的特效元件
- 🆕**V13／V14（2026-12-16）口嚼錠清除與捏熄菸蒂特效由 A 製作**（INTERFACES 第 34 節、DECISIONS 3.0-D52、D53）。B 要知道的：
  - V13：A 播放口嚼錠光環（淡青，從玩家腳下擴散到 15 公尺）＋被清掉的煙霧區冒白色光點。✅**A 已代改（經 A 同意，2026-12-16）**：`ItemVfxFeedback.cs` 的口嚼錠波紋（`GumWaveRoutine`）已刪除，提示文字 Toast 保留。**請 B 先拉 develop 再改這個檔案**
  - V14：A 在捏熄的那一刻於香菸菸頭播小火星＋細煙（故事一、第三階段 QTE）。✅**A 已代改（經 A 同意，2026-12-16）`CigaretteAndExhaleVfx.cs`（V01），請 B 先拉 develop 再改這個檔案**：① 火星與細煙改成跟著 NPC 手上香菸（`HeldCigarette`）的菸頭，原本寫死的位置在換模型後會浮在頭上；吐煙改從 Humanoid 頭部前方（Inspector 新增 `_mouthForwardFromHead`、`_mouthDownFromHead`）；② 手上的香菸一掉落（捏熄、走開）就熄滅、不冒熄滅白煙（煙由 V14 負責），故事一爸爸捏熄後火光不熄的問題一起修好。找不到香菸、模型不是 Humanoid 時照舊用 `_cigaretteOffset`／`_mouthOffset`
  - 煙霧區外觀 `SmokeZoneVisual` 不用改（被清掉時直接消失，A 的白色光點補上消失的感覺）
  - GameScene 不用改
- 🆕**ANI07–09（2026-12-16）開場路人動手動畫由 A 製作**（INTERFACES 第 35 節、DECISIONS 3.0-D54）。B 要知道的：
  - ✅**A 已代改（經 A 同意）`OpeningSequence.cs` 的 `RouteA_PunchAndRestartRoutine`，請 B 先拉 develop 再改這個檔案**：路人跑到 `NpcAnimationDriver.GetAttackDistance(...)` 就停（小朋友停在 3 公尺丟棒棒糖）；動手改成 `NpcAnimationDriver.TryPlayAttack(passerby, player, onHit)`，等命中才讓玩家暈倒；回傳 false（路人沒有模型）時照舊把 `attackProp` 往前推。**不要把 `attackProp` 的 localPosition 推動改回無條件執行**（道具已綁在手骨頭上）
  - 開場三位路人的道具（`AttackProp_Item_Cane／Lollipop／Hanger`）遊戲開始時會被 A 的程式移到右手，**B 不用、也不要再手動擺位置**
  - 音效、特效請接 `NpcAnimationDriver.OnAttackMoment`（`Impact` 命中、`Release` 放手、`ProjectileHit` 棒棒糖打到、`Finished` 播完）；命中鏡頭震動 A 已經做了
  - GameScene 不用改

## B 必須照著 docs/INTERFACES.md 實作的介面（2.x 舊說明，v3.1，A11 更新：2026-11-25）
**B 要看 INTERFACES.md 的：第 0 節（共用型別）、第 4 節（PhaseManager 給 B 的事件與方法）、第 5 節（教學發光）、第 6 節（TaskHint）、第 8 節（PlayerController 鎖操作、TeleportTo、SetCameraOverride）、第 11 節（SmokeSource 拒絕懲罰）、第 12 節（ItemRewards）、第 14–15 節（BOSS 事件）、第 17 節（B 擁有的類別）、第 18 節（三條流程）、第 22 節（第三階段起點）。**

**A11 的變動（B 要注意）**
- `PhaseManager` 已完成：GameScene 的 **GameManager 物件上要掛 `PhaseManager` 和 `TutorialManager`**（B 在 GameScene 加）
- 第三階段淨化進度**固定 60%**，打倒 BOSS 才 100%；淨化里程碑事件 `PhaseManager.OnPurificationMilestone(20/60/100)`
- 事件回報要照順序：先 `ReportEventAccepted(n)` 才能 `ReportEventCompleted(n)`；拒絕後重新接受也是呼叫 `ReportEventAccepted(n)`；事件一不能拒絕；編號、順序不對會被忽略並印黃色警告
- A11 已經（經 A 同意）代改 `Opening/OpeningSequence.cs`：拒絕路線**車庫門開好就呼叫 `NotifyOpeningFinished()`**、移除 OnGUI 的「新手引導」文字。B 請先拉 develop 再改這支檔案
- 第三階段起點（第 22 節）：✅A19 `Phase3StartPoint` 已建立，請 B 在 GameScene 放一個；重新挑戰時（`Phase3Checkpoint.IsRetryPending`）開場不播放（B 已完成）

**A12 的變動（2026-11-30，B 要注意，見 INTERFACES 第 5 節）**
- 新手教學完成。B 在 GameScene：GameManager 物件掛 `PhaseManager`、`TutorialManager`，把這三樣拖進 TutorialManager：① 車庫外的空物件（地面高度，`_moveTarget`）② 一隻 `SmokeMonster_Small`（`_tutorialMonster`，不要放在生成器點位上）③ `Prefabs/Tutorial/TutorialMarker.prefab`（`_markerPrefab`）
- 發光外觀只改 `TutorialMarkerVisual.prefab`（不要加碰撞體）
- **B10 要注意**：教學菸怪 `PurificationUnits` 要是 0（現在的 `SmokeMonster` 會加 15%，進第一階段時才歸零）；`SmokeMonsterSpawner` 不要在開場就生成菸怪（改成聽 `OnPhaseChanged(Phase1)`，不要生大型）

**A17 的變動（2026-11-30，B 要注意，見 INTERFACES 第 4、13 節）**
- 寶箱完成：Prefab 在 `Assets/_Project/Prefabs/Chest/`。**B 只改 `TreasureChestVisual.prefab`**（外觀、開箱動畫）；I4 把 `TreasureChest.prefab` 放到 GameScene 吸菸室旁（只能有一個）
- 開箱動畫接 `TreasureChest.OnChestOpened`；Visual 上的腳本用 `GetComponentInParent<TreasureChest>()`，在 OnEnable 監聽、OnDisable 取消
- GameScene 還需要：PhaseManager、TutorialManager、`Boss.prefab`、C 的 `InventoryUI.prefab`（放在畫面 Canvas 底下；沒有背包時寶箱給的噴霧會遺失）
- 沒有人監聽 `OnBossIntroRequested` 時現在會自動跳過登場。**B16 一監聽就一定要呼叫 `NotifyBossIntroFinished()`**

- **菸怪**（B10、B12）：`SmokeMonster` 實作 `IHittable`；`MonsterGroup Group`、`OnDefeated`／`OnAnyDefeated` 事件；（🆕A24 改）被擊敗呼叫 `GameManager.Instance.AddMonsterPurification(Group)`
  - （🆕A24 改）生成時只設定 `Group`，點數由 GameManager 決定（教學 0、第一階段 40、空檔 25、故事 0）。舊的 `PhaseManager.GetMonsterUnits`、`SmokeMonster.PurificationUnits` 已 Obsolete
  - **拒絕幫忙（B12，A15 已完成 A 的部分，見 INTERFACES 第 4、11、17 節）**：A15 改版——**煙霧不擴大**；改成拒絕期間暴露值全場每秒 +2、A 的 `RefusalMonsterSpawner` 每 3 秒在玩家附近補生成菸怪（透明度淡入，接任務後淡出刪除）、NPC 台詞 → 警告文字。全圖無法消除、計時、恢復、換場景清除**都由 A 處理**，B **不用寫計時**（照原本呼叫 `ReportHelpRefused(n)`／`ReportEventAccepted(n)` 就會開始／結束）。B 要做：
    1. `SmokeMonster.TakeHit` 一開始先檢查 `SmokeSource.IsIndestructible`：true → 播「打不動」回饋（例如彈開、灰色閃一下），**不算這一下**、直接 return
    2. 監聽 `SmokeSource.OnRefusalStateChanged(bool)` 換「打不掉」的外觀；出生時在 **Awake／OnEnable**（不要在 Start，會和 A 的淡入互相蓋掉）讀 `SmokeSource.RefusalActive` 決定初始外觀。**這是 static 事件：OnEnable 加、OnDisable 一定要取消**
    3. `AffectedByRefusal`：A 的 SmokeSource 看到同物件有 `SmokeMonster` 會自動設成 true，B 可以不設（Awake 設 true 也可以，不衝突）
    4. GameScene：在 GameManager 物件上加 `RefusalMonsterSpawner`，把 `SmokeMonster_Small.prefab` 拖進「菸怪 Prefab」
    5. 跟隨 NPC：監聽 `PhaseManager.OnRefusalNpcLine(事件編號, 台詞)`，讓 NPC 說這句（對話框或頭上文字），**講完一定要呼叫 `PhaseManager.Instance.NotifyRefusalNpcLineFinished()`**，A 才會顯示警告文字
    6. 不要改 `SmokeSource` 的半徑或倍率來做外觀；煙霧不擴大，**不用**做粒子縮放（🆕A25：`SmokeSource.RefusalMultiplier`、`SetRefusalState(bool, float)` 已標 Obsolete，B 本來就沒有用到，不用改）
    7. 🆕A25：拒絕期間的暴露值規則（全城每秒 +2、不下降；在煙霧裡取煙霧速度與 +2 較大者；中斷時停）**全部在 A 的 ExposureSystem**，B 不用做任何事。「是否拒絕中」請讀 `PhaseManager.IsHelpRefused`／`OnHelpRefusedChanged`
  - 生成時機：監聽 `PhaseManager.OnPhaseChanged(Phase1)`（5 隻）、`OnEventGapStarted`（每次 2 隻）；故事地點 3 隻由故事事件生成
- **開場**（B7）：`OpeningSequence` 監聽 `RouteManager.Instance.OnRouteChosen`
  - 接受路線：隨機一位路人演出，結束呼叫 `RouteManager.Instance.NotifyOpeningFinished()`（重新載入由 RouteManager 處理，**不要自己 `LoadScene`**）
  - 拒絕路線：**車庫門開好時就呼叫 `NotifyOpeningFinished()`**（新手教學從車庫裡的第 1 步開始），並移除 OnGUI 的「新手引導」文字（改由 TutorialManager 的任務提示）——**A11 已代改完成**
  - `AlleyExitTrigger` 已標記 Obsolete、A11 起不做任何事：B 從 GameScene 的物件上移除這個元件（目前還掛著）
- **新手教學發光**：監聽 `TutorialManager.OnStepChanged`，讀 `MoveTarget`、`TutorialMonster`；`GameScene` 的 TutorialManager 欄位由 B 拖入
- **故事事件**（B9、B11、B12）：B 建立 `StoryEventDirector`、`StoryEventData`（ScriptableObject）、`StoryTeleporter`（名稱、成員見 INTERFACES 第 17 節）
  - 監聽 `PhaseManager.OnStoryEventRequested(n)` → NPC 跑來求救；回報用 `PhaseManager.ReportEventAccepted／ReportHelpRefused／ReportEventCompleted(n)`
  - 拒絕後 NPC 跟著玩家、實作 `IInteractable`，按 E **再跳一次「要幫忙嗎？」**；再拒絕一次時一樣呼叫 `ReportHelpRefused(n)`（暴露值、補生成繼續、不重新開始；台詞會再出現一次）
  - NPC 跟隨可以監聽 `PhaseManager.OnHelpRefusedChanged(bool)`；暴露值與菸怪的效果 A 已經處理（見上面「菸怪」）
  - 給道具用 `ItemRewards.Grant(ItemType)`（事件一貼片、事件二口嚼錠；藏寶圖由 PhaseManager 處理）
  - 任務提示用 `TaskHint.SetTask("StoryEvent", 文字)`；對話用 C 的 `DialogueUI.Show(...)`；「要幫忙嗎？」改用 C 的 ChoiceUI（HelpPromptUI 已在 A21 刪除）
  - 傳送用 `PlayerController.TeleportTo(...)`，期間 `GameManager.SetTimerPaused("Teleport", true)`、`PlayerController.SetControlLock("Teleport", true)`
- **BOSS 外觀與演出**（B13、B15–B17）：BOSS 的移動（起飛、降落、天上高度）、碰撞體、傷害判定是 A 的；B 只做模型（子物件）、動畫、特效
  - 🆕（A16-1）**外觀縮小由 B 做**（B15）：BOSS 的根物件不會縮放。請監聽 `BossController.OnSizeLevelChanged(等級 0–3)`，把 `BossVisual` 縮放成 `BossController.Instance.SizeScale`（1／0.85／0.7／0.55【暫定】）；A 會讓碰撞體和菸圈發射點跟著同一個倍率縮小。血量回升時等級會變回來（變大、飛高）
  - 🆕（A16-1）開打先在天上；天上 12 秒、地面 8 秒輪流。`OnStateChanged(Sky)` 時開始起飛、`OnStateChanged(Ground)` 時開始降落（各 1.5 秒，A 移動根物件）；`StateTimeRemaining` 可以做「快要降落」的預告
  - （A14）Prefab 在 `Assets/_Project/Prefabs/Boss/`：**B 只改 `BossVisual.prefab`、`SmokeRingVisual.prefab`**（巢狀放在 A 的 `Boss.prefab`、`SmokeRing.prefab` 裡）；不要改 A 的 Prefab，Visual 裡不要加碰撞體或邏輯腳本。B13 把 `Boss.prefab` 拖進 GameScene 並設定 BossController 的 `_groundPoint`（場景裡只能有一個 BOSS）
  - （A14）**菸炮取消**：天上也吐同一種菸圈。菸圈特效接 `BossAttack.OnSmokeRingFired(起點, 方向)`；`OnCannonFired`／`OnCannonLanded` **A16-1 已刪除**。口嚼錠只清煙霧區、不清菸圈（`ClearableSmoke.OnCleared` 照樣觸發）
  - 🆕（A16-1）天上的菸圈沒打中、落到地面時留下 3 秒煙霧區：A 的 `SmokeZone.prefab` 裡巢狀 **`SmokeZoneVisual.prefab`（B）**，B 只改這個 Visual（暫時是深灰色圓盤，半徑 3 公尺，大小可讀根物件 `BossSmokeZone.Radius`）；落地瞬間的特效、音效接 `BossAttack.OnSmokeZoneSpawned(位置, 半徑, 秒數)`
  - （A14）BOSS 在地面、天上（A16-1）時根物件都會水平轉向玩家（紅色小方塊 `DevNose` 是 A 暫時標示正面用，不用理它，換正式模型後 A 會刪掉）：`BossVisual.prefab` 的模型正面請朝 +Z
  - 監聽 `PhaseManager.OnBossIntroRequested` 播登場 → `PhaseManager.NotifyBossIntroFinished()`（重新挑戰會再播一次）。（A27）登場後直接開戰，沒有規則視窗
  - 🆕（A27）重新挑戰時玩家可以**按左鍵跳過**登場（左鍵由 A 讀，B 不要自己讀）：監聽 `PhaseManager.OnBossIntroSkipped` → 立刻停止動畫、把 BOSS 和吸菸者放到動畫結束的位置、放開自己的 `"Cutscene"` 鎖與鏡頭；跳過時**不用**再呼叫 `NotifyBossIntroFinished()`
  - 🆕（A16-2）**吸菸 NPC**：Prefab 在 `Assets/_Project/Prefabs/Smokers/`，4 位各一組：`SmokerNPC_Dad／FriendA／FriendB／Grandpa.prefab`（A）裡巢狀 **`SmokerNPCVisual_○○.prefab`（B，只改這 4 個 Visual）**
    - B13：把 4 個 `SmokerNPC_○○.prefab` 放進 GameScene 的街上（彼此距離 > 4 公尺，煙霧才不會重疊），或在各自 Inspector 的「街上位置」（`_streetPoint`）拖一個空物件。他們第一、二階段會自己藏起來，進入第三階段才出現
    - 動畫、特效：`SmokerNPC.OnBeganSmoking`（BOSS 戰開始時點菸）、`OnSnuffed`（菸被捏熄）
    - B16 預留接口：登場演出時可以移動吸菸 NPC 的根物件（從吸菸室跑到 `StreetPoint`）；BOSS 戰開始時 A 會再把他們放回 `StreetPoint`
  - 🆕（A16-2）最終局面的物理攻擊動畫：`BossAttack.OnMeleeWindup`（預備 0.6 秒）、`OnMeleeSwing(有沒有打中)`；最終局面時 `OnStateChanged(Final)`（在天上會先降落）
  - 監聽 `BossController.OnStateChanged`、`OnSizeLevelChanged`、`BossHealth.OnBossDamaged`、`BossAttack` 的事件、`PlayerEffects.OnSprayFired(起點, 終點, 有沒有打中)`、口嚼錠清除特效聽 `ClearableSmoke.OnCleared(中心, 半徑)`（A13 起取代 `BossAttack.OnSmokeCleared`）
  - 監聽 `PhaseManager.OnEndingRequested` 播結局 → `PhaseManager.NotifyEndingFinished()`（A14：**一監聽就一定要在播完時呼叫**，否則遊戲不會結算；沒有人監聽時 A 會直接結算）
  - 受擊特效：`BossHealth.OnBossDamaged(傷害, 來源)`，來源 `DamageSource.PlayerMelee`（近戰）／`Spray`（噴霧）
  - 過場鏡頭用 `PlayerController.SetCameraOverride(點)`，不用再把 PlayerController 停用
- 畫面效果讀 `ExposureSystem.VisualExposure`（不變）
- 會被玩家按 E 互動的 NPC 實作 `IInteractable`；**不要自己讀 E 鍵或 Q 鍵**。需要額外條件（例如要面向 NPC）時，可以另外實作可選介面 `IInteractCondition`（A13，見 INTERFACES 第 2 節）
- **INTERFACES 還沒寫的名稱不要自己發明**，不夠用請 B 去找 A
- B7 要在 Unity 的 Project 視窗刪除：`EscortNPC`、`SafeZone`、`GuideLine`、`Assets/_Project/UI/InGameMenu.cs`（暫停選單改由 C 做）
- 標記 `[Obsolete]` 的東西（黃色警告）**不要自己刪**，等各自的刪除任務

## B 的任務清單（分工表）
完整分工見 Google 試算表「煙煙一息 分工大表」。第一次檢核的 B1–B6、I2、F2 已完成。

### 第二次檢核（12/03：整局可從頭玩到尾）
| 日期 | 編號 | 內容 | 前置 |
|---|---|---|---|
| 11/23 | B8 | GameScene 外圍灰盒：故事地點 1–3、吸菸室、寶箱、4 位吸菸 NPC 位置 | — |
| 11/24 | B7 | 刪除護送模組；接受路線改為隨機一位路人（咳嗽 → 台詞 → 動手 → 暈倒） | A10 |
| 11/25 | B10 | 菸怪在出生點附近遊走；依階段生成 | A11 |
| 11/26 | B9 | 故事事件流程：NPC 求救、淡出傳送、返回街道 | A11、B8、C8 |
| 11/27 | B11 | 事件一至三演出：對話、E 互動、結局、交付道具 | B9、C8 |
| 11/28 | B12 | 拒絕幫忙：菸怪無法消除、煙霧擴大、NPC 跟隨 | B9、B10、A15 |
| 11/29 | B13 | 吸菸室、BOSS 簡單外觀與位置、吸菸 NPC 擺放（11/30 預留補進度） | B8、A14 |
| 12/01 | I4 | 把所有 Prefab 放進 GameScene | I3 |
| 12/02 | F5 | 檢查場景、碰撞與效能 | T2 |

### 第三次檢核（12/17：可發表版本；依試算表「第三次檢核完整進度」分頁）
| 日期 | 編號 | 內容 | 前置 |
|---|---|---|---|
| 12/07 | B18 | PrologueSequence：序章灰色城市鏡頭與三行旁白、車庫第一幕佈景、巷子三位路人；第一幕只能看與點擊；**重新選擇時不重播序章**（`RouteManager.HasSeenPrologue`） | A22 |
| 12/08 | B19 | OpeningSequence：接受路線改第一幕三位路人隨機一位；拒絕路線朋友點菸 → 煙化成第一隻小菸怪、畫面變灰、字幕 → 車庫門打開 | B18 |
| 12/08 | B20 | StoryEvent 改成可設定的步驟序列（INTERFACES 第 25 節，**先和 A 確認**）；完成時回報；移除故事一、二的菸怪；舊的 `Input.GetKeyDown(E)` 改成 `IInteractable` | A22 |
| 12/09 | B21 | 故事一接新流程（求救圖示 → 選項 → 傳送 → 塗色 → 捏熄菸蒂與遞畫 → 選項 → 爸爸走向吸菸室 → 交付貼片）。**選項 B 只改台詞、兩個選項都算接受** | B20 |
| 12/09 | B22 | 故事二接新流程（**淡入淡出傳送**，不做跟隨步行、NpcFollowGuide）：選項（拒絕觸發拒絕機制）→ 文字重組 → 就診紀錄 → 交付口嚼錠 | B20 |
| 12/10 | B23 | 故事三接新流程：選項（可拒絕）→ 相簿 → ~~阿公身旁 3 隻菸怪~~（I5 取消）→ 空白鍵調小音量（I5 決定照 B 的做法）→ 翻頁動畫（自動）→ 阿公走向巷口 → **老奶奶交付**（「老奶奶似乎有東西想交給你。」）→ 藏寶圖 | B20 |
| 12/10 | B24 | 拒絕機制新版（故事二、三）：NPC 台詞 → 警告 → 跟隨；菸怪「打不動」回饋、淡出外觀、場景設定。**補生成菸怪由 A 的 RefusalMonsterSpawner 負責**（INTERFACES 第 26 節） | B20、A25 |
| 12/10 | I6 | 第一波新 Prefab 放進 GameScene（**照 `docs/integration/I6_GameScene_B.md`**：C 的 Interfaces、MiniGameHost、NpcStatusIcon ×3、A 的 BossHintDirector；拿掉 RulesIntroWindow、C2OpeningDialog、HelpPromptUI；改 7／8／9 鍵） | I5 |
| 12/11 | B25 | AmbientDialogue＋AmbientDialogueManager（`Scripts/Ambient/`，INTERFACES 第 30 節）。**第一個 commit 先交資料類別**，C27 才能建資料 | A23 |
| 12/11 | B27 | 菸怪受擊表現：**粒子、消散**（監聽 `PlayerAttack.OnHitResolved`，只處理 `!info.IsBoss`）。**閃白與後退改由 A 的 `HitReaction` 做（DECISIONS 3.0-D27～D29），B 不用做**；BOSS 閃紅已由 A 代改停用（`BossVisualFeedback.HandleBossDamaged` 直接 return，程式保留，B 可決定要不要刪）。被擋下（`Blocked`）時 A 不閃白、不後退，B 的「打不動」回饋照舊（`Blocked` 為 true 是「打不動」；噴霧命中 `Source == Spray` 只會是 BOSS；最後一下時 `TargetComponent` 下一幀可能已刪除，先檢查 null）。頓幀、鏡頭震動由 A28 負責，B 不用做；BOSS 落地想震鏡頭可呼叫 `CameraShake.EnsureOnMainCamera()?.Shake(秒, 公尺)`。🆕A28：BOSS 被打中本體會後退、天上會在地圖內到處飛（地面光圈本來就跟著 BOSS 位置，不用改）；**GameScene 的 `PlayAreaWalls`（四面牆）請不要改名稱**，BOSS 用它決定飛行範圍（DECISIONS 3.0-D30～D32） | ✅A28 |
| 12/11 | B14 | BOSS 正式外觀與模型、地面／天上動作 | — |
| 12/12 | B26 | 街上配置四類環境 NPC（各至少 2 位） | B25 |
| 12/12 | SND02 | 劇情音效：咳嗽、AI 短劇、奶奶哼歌（自製旋律）、車庫門、傳送 | — |
| 12/12 | B15 | 菸圈、煙霧區特效；BOSS 隨血量降低高度並縮小 | B14 |
| 12/13 | B16 | BOSS 登場動畫（**登場後直接開戰，沒有規則視窗**） | B14、S04 |
| 12/14 | B17 | 結局動畫：BOSS 遺言、綠色無煙城市 | B14、S15 |
| 12/14 | I8 | 第二波新 Prefab、動畫與正式美術放進 GameScene | I7 |
| 12/16 | F8 | 檢查場景、碰撞與效能 | T4 |

另有美術任務（S01–S15、M01–M02、V01–V04、V06、V10、V15–V16、D02、D13、ANI06、ANI12–13、ART02、ART04）見試算表。

## 注意
- 需要安裝套件（例如後製效果）或修改 Project Settings 時，**不要自己做，請 B 去找 A**
- 介面不夠用時，**不要自己改 INTERFACES.md 或 A 的腳本**，請 B 去找 A
