# ANI07–ANI09 開場路人動手動畫 交接說明（給 B 與 ANI15）

> 擁有者：A。2026-12-16。規格：DECISIONS 3.0-D54；介面：INTERFACES 第 35 節。
> 企劃書出處：GDD 3.0 §3.3（路線 A：接受香菸的三位路人表）、§10.1（巷子裡的曬衣奶奶、跑過的小朋友、下班的爸爸→3.0-D39 改媽媽）、§16.1（開場（接受）驗收）。

## 1. 做了什麼

| 動作 | 角色 | 道具 | 動畫檔 | 片段 | 預設速度 | 關鍵時間點（Key Time） | 停下距離 |
|---|---|---|---|---|---|---|---|
| ANI07 揮拐杖 | P08 老奶奶 `Passerby_Grandma` | D06 `Item_Cane` | `Models/Animations/NPC/Anim_NPC_SwingCane.fbx`（2.0 秒） | `NPC_SwingCane` | 0.8 倍 | 0.43 命中 | 1.1 m |
| ANI08 丟棒棒糖 | P03 小朋友 `Passerby_Kid` | D07 `Item_Lollipop` | `Anim_NPC_ThrowLollipop.fbx`（2.2 秒） | `NPC_ThrowLollipop` | 1.1 倍 | 0.40 放手 | 3.0 m |
| ANI09 揮衣架 | **P10 媽媽** `Passerby_Mom` | D08 `Item_Hanger` | `Anim_NPC_SwingHanger.fbx`（2.03 秒） | `NPC_SwingHanger` | 1.0 倍 | 0.43 命中 | 1.0 m |

- 來源：Mixamo（Without Skin、30 fps），匯入成 Humanoid、和 ANI05 共用玩家的 Avatar，根位移全部鎖住（Root Motion 關閉）。
- Key Time 的預設值是 Claude 讀 FBX 骨架估的「手揮最快的那一刻」；選單 1 會在 Unity 裡再量一次並印出建議值。

## 2. Editor 選單（Tools/Smokee）

1. `A - ANI07-09 1. 設定動手動畫匯入`：三個 FBX 設成 Humanoid、切片段、分析關鍵時間點與道具會不會穿過身體（報告在 Console）。
2. `A - ANI07-09 2. 重建 NPC Animator Controller（含動手）`：和 `A - ANI05 2` 相同，上半身層多三個動手狀態。**以後重跑 ANI05 選單 2 也會一起建立，不會不見。**
3. `A - ANI07-09 3. 建立動手測試場景`：`Scenes/TestScene_A_NpcAttack.unity`。

## 3. 怎麼用（給 B）

```csharp
// 開場（A 已代改 OpeningSequence，下面只是說明）
float stop = NpcAnimationDriver.GetAttackDistance(passerby, _attackDistance); // 跑到這個距離就停
bool hit = false;
if (NpcAnimationDriver.TryPlayAttack(passerby, player, () => hit = true))
{
    while (!hit) yield return null;   // 命中（棒棒糖是打到玩家）才往下：玩家暈倒
}
else { /* 路人沒有模型：照舊推 attackProp */ }
```

- 直接呼叫也可以：`driver.SwingCane(target, onHit, onFinished)`、`ThrowLollipop(...)`、`SwingHanger(...)`。
- 音效、特效對時間：
  ```csharp
  driver.OnAttackMoment += (npc, moment) =>
  {
      if (moment == NpcAttackMoment.Impact) { /* 拐杖、衣架打到的聲音 */ }
      if (moment == NpcAttackMoment.Release) { /* 丟出去的咻聲 */ }
      if (moment == NpcAttackMoment.ProjectileHit) { /* 棒棒糖打到 */ }
  };
  ```
- 命中時 driver 已經震鏡頭（0.15 秒、0.05 公尺，跟著設定的震動強度），B 不用再震。

## 4. 道具綁手

- driver 在開始時找根物件底下名稱以 `AttackProp_` 開頭的物件（或 Inspector `_attackProp` 指定的物件），移到右手骨頭下的 `AttackSocket_R`。插座位置用手骨＋手指骨自動算出「握拳的掌心」，方向：+Y 朝大拇指側、+Z 朝手指。
- 每種道具再加 Inspector 的 `Prop Position`／`Prop Euler`（拐杖預設轉 180°，讓杖身從大拇指那側伸出去打人；棒棒糖、衣架 0°）。
- 道具一直拿在手上（3.0-D54）；小朋友丟出去後手上那支藏起來，下次再丟會重新出現（`ResetAttackProp()` 也會）。
- 道具的碰撞體會被關掉；丟出去的棒棒糖沒有剛體，路線由 `ThrownProp` 計算。

## 5. 套用到 B 的 NPC（ANI15）要注意

- GameScene 的三位開場路人已經有 driver 與 `AttackProp_…` 道具（ANI05 選單 6），**不需要再改場景**；換別的 NPC 時照同樣結構：根物件＋`Visual`（Humanoid 模型）＋`AttackProp_道具名`＋`NpcAnimationDriver`（Controller = `NpcAnimator.controller`）。
- 不要再用程式移動道具的 localPosition（會把道具推離手）。
- 開場鏡頭是 B 的側面鏡頭；老奶奶、媽媽的動作只動上半身（腳維持待機），跑步停下時會自然接上。
- 玩家的 `player.position` 若不是腳底，棒棒糖的瞄準高度要改 Inspector「丟棒棒糖的飛行 → Throw Aim Height」（預設 1.1 公尺）。
- B 的 ANI06（`StoryNpcGestureAnimator`）是縮放根物件的小動作，只掛在故事 NPC，和這裡不衝突；如果之後要掛到開場路人身上，縮放會影響道具大小，請先和 A 討論。
