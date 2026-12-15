# ANI01–ANI04 玩家動畫 交接說明（給 ANI15、ART01）

> 擁有者：A。完成日期：2026-12-15（commit `1911f30`，分支 `feature/A-core`）。
> 介面見 `docs/INTERFACES.md` 第 8、33 節；規則見 `docs/DECISIONS.md` 3.0-D43、D44。

## 一、做了什麼
| 編號 | 動作 | 觸發 |
|---|---|---|
| ANI01 | 待機、走（前後左右）、跑（前後左右）、跳（起跳、空中、落地） | 玩家實際速度、`PlayerController.OnJumped`、是否著地 |
| ANI02 | 揮拳（右手） | `PlayerAttack.OnAttack`（**判定時間沒有改**，動畫只是外觀） |
| ANI03 | 吸菸（右手拿菸）、咳嗽、暈倒 | 開場選「接受」；暴露值 100 時每 4 秒咳一次（中斷時不咳）；開場被打倒 |
| ANI04 | 噴霧（左手）、捏熄 | `PlayerEffects.OnSprayFired`；QTE 連打 E 期間；故事一捏熄演出 |
| — | 第三階段左手拿著快捷欄選到的道具（貼片、口嚼錠、噴霧） | C 的 `Inventory.SelectedItem`（只讀） |

**現在玩家還是膠囊**：`Player.prefab` 已經掛好兩個元件，但沒有模型時什麼都不做。ART01 放入模型後自動生效。

## 二、檔案位置
| 檔案 | 說明 |
|---|---|
| `Assets/_Project/Models/Animations/Player/Anim_Player_*.fbx`（13 個） | Mixamo 動畫（Without Skin；WalkBack 是 With Skin，用來建 Avatar）。Git LFS |
| `…/Player/PlayerAnimator.controller` | Animator Controller（選單 2 產生，**不要手動改**，要改請改選單程式再重跑） |
| `…/Player/PlayerMask_UpperBody.mask`、`PlayerMask_LeftArm.mask` | 圖層遮罩 |
| `…/Player/Player_HoldLeft.anim` | 左手「拿著東西」的姿勢（肌肉值） |
| `Assets/_Project/Scripts/Player/PlayerAnimationDriver.cs` | 讀遊戲狀態 → 設定動畫參數 |
| `Assets/_Project/Scripts/Player/PlayerHandProps.cs` | 手上的道具（香菸、貼片、口嚼錠、噴霧） |
| `Assets/_Project/Scripts/DevTools/PlayerAnimTestDriver.cs` | 只給動畫測試場景用的假操作 |
| `Assets/_Project/Editor/PlayerAnimationTools.cs` | 選單 ANI 1～5 |
| `Assets/_Project/Editor/Story1SnuffSetupTools.cs` | 選單「A - 故事一改成玩家捏熄」（已執行過） |
| `Assets/_Project/Scenes/TestScene_A_PlayerAnim.unity` | 動畫測試場景（P01 + 假操作，不用遊戲系統） |
| 待機、走、跑 | 用 Hodaart 包附的 `Idle`、`Walking`、`Running`（Humanoid、原地、循環） |

## 三、選單（`Tools/Smokee/`）
| 選單 | 用途 | 什麼時候要重跑 |
|---|---|---|
| A - ANI 1. 設定動畫匯入 | Humanoid、Avatar、裁切、鏡像、跳躍拆三段、Root Motion 烘進姿勢 | 換 FBX 或改裁切時間 |
| A - ANI 2. 建立 Animator Controller | 重建 Controller（保留 GUID，Prefab 的參照不會斷） | 改參數、狀態、轉換、揮拳速度時 |
| A - ANI 3. 建立動畫測試場景 | 重建 `TestScene_A_PlayerAnim` | 測試場景壞掉時 |
| A - ANI 4. 玩家 Prefab 加上動畫元件 | Player.prefab 掛 `PlayerAnimationDriver`、`PlayerHandProps` 並填參照（重複執行只補參照） | 已執行過 |
| A - ANI 5. 測試：在目前場景的 Player 底下放 P01 | **只在 TestScene_A 系列**：放 P01、關膠囊、填 `_bodyRenderers` | 想在測試場景用真實系統測動畫時 |

## 四、Animator 參數
| 參數 | 類型 | 誰設定 |
|---|---|---|
| `MoveX`、`MoveZ` | float | 本地速度 ÷ 走路速度；走 = 1、跑 = 2（平滑 0.1 秒） |
| `Grounded` | bool（預設 true） | 離地超過 0.15 秒才變 false；CharacterController 被關掉時當作在地面 |
| `Jump`、`Punch`、`Cough`、`Smoke`、`Spray`、`Faint`、`Revive` | trigger | 見第一節；`Revive` 只有測試場景用 |
| `Snuffing` | bool | QTE 期間、故事一捏熄 1.1 秒 |
| `HoldingItem` | bool | 第三階段有選到道具 |

## 五、圖層
| 圖層 | 遮罩 | 內容 |
|---|---|---|
| Base | 全身 | Locomotion（2D Freeform Directional Blend Tree）、JumpStart → JumpAir → JumpLand、Faint（AnyState） |
| LeftHandHold | 左手臂 | Empty ↔ Hold（`HoldingItem`） |
| UpperBody | 上半身 | Empty、Punch（播放速度調成 0.45 秒播完）、Cough、Smoke、Spray（播到 85% 回 Empty）、Snuff（`Snuffing`） |

- 所有狀態 Write Defaults 關閉。暈倒時程式把 UpperBody、LeftHandHold 權重設 0。
- Root Motion 一律關閉：移動完全由 CharacterController 決定。

## 六、手上的道具（`PlayerHandProps`）
- 啟動時在 `Animator.GetBoneTransform(LeftHand／RightHand)` 底下建 `PropSocket_L`、`PropSocket_R`，道具 Prefab 生成在 socket 下（碰撞體關掉）。
- 道具預設在左手、香菸在右手（`_itemsInLeftHand`、`_cigaretteInRightHand`）。
- socket 會抵銷手骨的縮放（Hodaart 模型的骨架有縮放），所以偏移值單位是「公尺」。
- 各道具的位置、角度（A 在 P01 上調好的預設值）：

| 道具 | 位置 | 角度 |
|---|---|---|
| Socket（左右） | (0, 0.07, 0.02) | (0, 0, 0) |
| 貼片 | (-0.044, -0.04, 0.029) | (-67.08, -19.207, 17.272) |
| 口嚼錠 | (0.007, -0.061, 0.008) | (0, 0, 0) |
| 噴霧 | (-0.008, -0.059, 0.005) | (-108.367, 7.581, -97.294) |
| 香菸 | (0, 0, 0) | (0, 0, 0) |

- 執行中改 Inspector 數值會即時套用，可以邊看邊調，**停止 Play 前記下數字**再填回 Prefab。
- 第一人稱時道具全部隱藏（身體也被 PlayerController 藏起來）。
- 噴霧的噴口：噴霧 Prefab 裡名為 `SprayMuzzle` 的子物件（`PlayerHandProps.SprayMuzzle`）。

## 七、ART01：把正式模型放進 Player.prefab
1. 用 Prefab 模式打開 `Player.prefab`，把 `CharacterVisual_P01_Player` 拖到 `Player` 底下，位置、旋轉歸零（腳底對齊 CharacterController 底部）。
2. 關掉（或刪除）膠囊外觀 `Body`、`Nose`。
3. `PlayerController` 的 `_bodyRenderers` 改成模型的所有 Renderer（第一人稱時藏起來用）。
4. 模型的 Animator：Controller 可以留空（`PlayerAnimationDriver` 啟動時會自動套 `PlayerAnimator.controller`），**Apply Root Motion 關閉**。
5. 存檔，在 GameScene 按 Play 測試第八節的項目。
6. 換成別的模型時：必須是 **Humanoid** 骨架；道具角度可能要重新調（第六節）。

## 八、測試清單
| 項目 | 應該看到 |
|---|---|
| 走、跑、倒退、側走、停下 | 動作和移動方向一致，腳不明顯滑步 |
| 跳躍 | 起跳 → 空中 → 落地，落地後回到走路／待機 |
| 左鍵攻擊 | 揮右拳；**命中、扣血的時間和沒有動畫時一樣** |
| Esc 暫停 | 動作停住；繼續後接著播 |
| 命中頓幀 | 動作跟著變慢一下 |
| 對話、道具取得畫面 | 回到待機，不咳嗽 |
| 暴露值 100 | 立刻咳一次，之後每 4 秒一次 |
| 開場選「接受」 | 右手拿菸、吸菸；被打倒時播暈倒、香菸掉在地上 |
| 故事一 | 走近爸爸 → 爸爸台詞 → 按 E 捏熄 → 玩家做捏熄動作、爸爸的菸掉到地上 → 遞畫台詞 |
| 第三階段換道具（1／2／3、滾輪） | 左手拿著選到的道具；第一人稱看不到 |
| 噴霧 | 左手拿噴霧瓶噴 |
| QTE 連打 E | 捏熄動作持續到 QTE 結束 |

## 九、已知限制
- 故事一捏熄時玩家不會自動轉向爸爸。
- 吸菸動畫約 6.6 秒，玩家太快走到出口被打倒時會被暈倒中斷（正常）。
- 暈倒後停在倒地直到場景重新載入（接受路線本來就會重新載入）。
- 動畫來源與授權見 `docs/CREDITS_ASSETS.md`。
