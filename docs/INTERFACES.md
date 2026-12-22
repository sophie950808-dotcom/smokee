# INTERFACES.md — 共用介面規格（3.0／第三次檢核）

> 更新日期：**2026-12-16（ANI07–09：第 35 節 NPC 動畫——開場路人揮拐杖、丟棒棒糖、揮衣架；ANI05 的 NpcAnimationDriver 一併補上）**；**2026-12-16（V13／V14：口嚼錠清除與捏熄菸蒂特效——第 34 節新增 V13、V14，第 14 節 `ClearableSmoke.OnSmokeCleared`、第 15 節 `HeldCigarette.OnAnyDropped`／`TipPosition`）**；**2026-12-16（V05／V07／V11／V12：淨化特效——新增第 34 節 `PurifyFx`／`PurifyFxSpawner`／`HealEdgeGlow`／`TutorialGlow`，第 5 節發光提示改成 V07、第 12 節噴霧與貼片特效改由 A 播放）**；**2026-12-15（D12：第 25 節 `StoryStep` 新增 `Image`，Notice 提示視窗可顯示藏寶圖）**；**2026-12-15（ANI01–04：玩家動畫——第 8 節 PlayerController 新增唯讀成員與 `OnJumped`、新增第 33 節 `PlayerAnimationDriver`／`PlayerHandProps`／`StoryLocationController.OnPlayerSnuff`、第 25 節故事一改成玩家捏熄）**；**2026-12-15（A19：從第三階段重新挑戰完成——第 22 節起點流程定案、`Phase3StartPoint`、`OnPhase3Retry` 開始觸發、背包由 A 呼叫 `Inventory.SetCount` 還原）**；**2026-12-14（D01：第 15 節新增 `HeldCigarette`，捏熄後香菸掉到地上變菸蒂）**；**2026-12-12（A18：結算資料定案——頭銜、總分整數、失敗總分記 0、`CanRetryFromPhase3` 第三階段失敗為 true、`ScoreSettings`）**；2026-12-12（I5：第 25 節依 B 的實作定案、故事三取消菸怪、刪除 `MonsterSize.Large`）**；2026-12-11（A28：打擊回饋 HitFeedback／CameraShake、OnHitResolved 開始觸發、HitInfo.Source）**；2026-12-09（A26：數字鍵 1／2／3 使用道具；A27：BOSS 登場流程改版、重新挑戰可跳過登場）；3.0 版本 2026-12-07（A22）。依據 **`docs/GDD_3.0.pdf`**（舊的 GDD_v3.1 已作廢，移到 `docs/archive/`）與 `docs/DECISIONS.md`。
> 三人（以及三種 AI 工具）都必須照這份的名稱與參數寫程式。
> **要改這份文件，先在群組講，由 A 更新並合併進 develop。**
> C 使用 ChatGPT 時，每次請把這份文件（或相關段落）上傳／貼給 ChatGPT。
>
> 所有類別都**不使用 namespace**。事件一律是 C# `event Action<...>`。寫法：`→ 呼叫方法`、`⇒ 發出事件`。
> 「擁有者」= 唯一可以修改這支檔案的人。
> 標 **🆕3.0** = 第三次檢核新增或改變；沒有標 3.0 的 🆕、🆕A○○ 是第二次檢核的舊標記。
> 標 **⚠️Obsolete** = 已標記即將移除（還能用，但會出現黃色警告，見第 20 節）。**不要自己刪**，等各自的刪除任務。
> 標【待 B 確認】【待 C 確認】= A 在群組確認後才定案，確認前先不要實作那一部分。

## 3.0 更新重點（A22，2026-12-07）
- 規則改變見 `docs/DECISIONS.md`「3.0 已決定的規則」：拒絕只在故事二、三；故事二淡入淡出傳送；空檔 20 秒（清完提前）；QTE 2 秒 8 次；淨化 = 故事完成制（每段 +100）；取消第三階段規則介紹視窗；數字鍵 1／2／3 使用道具。
- 🆕3.0 新增第 23–32 節；舊的第 0–22 節保留，3.0 有改變的地方在該節開頭或結尾加了「🆕3.0」段落。
- 🆕3.0 新增資料夾：`Scripts/MiniGames/`（C）、`Scripts/Ambient/`（B）。

### A22 已建立／修改的 A 程式（現在就能編譯、可以先照名稱寫）
| 檔案 | 成員 | 狀態 |
|---|---|---|
| `Core/GameTypes.cs` | `StoryState`、`MiniGameType`、`BossHintId`、`PurificationSource`、`NpcIconState`、`HitInfo`、`MonsterGroup.Refusal` | ✅ 可用 |
| `Core/GameManager.cs` | `IsInterrupted`、`SetInterrupted`、`OnInterruptChanged`、`InterruptKeys`、`OnPurificationAdded`、`AddPurification(int, PurificationSource)`；🆕A23 `GetInterruptDuration`；🆕A24 `GetMonsterUnits(MonsterGroup)`、`AddMonsterPurification(MonsterGroup)` | ✅ 可用（中斷防呆 ✅A23；類別制 ✅A24） |
| 🆕A23 `Core/InterruptWhileActive.cs` | 掛上去：物件啟用就中斷、停用就解除（第 23 節） | ✅ 可用 |
| `Core/PhaseManager.cs` | `GetStoryState`、`IsStoryCompleted`、`CompletedStoryCount`、`CanRefuse`、`OnStoryStateChanged`、`StoryCompletedUnits`；🆕A24 `IsStoryRewarded(int)` | ✅ 可用（故事完成 +100、空檔 20 秒 ✅A24；取消規則視窗在 A27） |
| `Core/RouteManager.cs` | `HasSeenPrologue`、`MarkPrologueSeen()`、`ClearPrologueSeen()` | ✅ 可用 |
| `Core/ItemRewards.cs` | `Grant(type, onClosed)`、`OnItemPresentRequested` | ✅ 可用 |
| 🆕 `Core/GameSettings.cs` | `CameraShakeIntensity`、`MasterVolume`、`OnSettingsChanged` | ✅ 可用 |
| `Player/PlayerEffects.cs` | `IsItemUsable(type)`、`OnItemHotkeyPressed`；🆕A26 `NearbySmokeZoneCount`、`HasHotkeyListener` | ✅ 可用（數字鍵 ✅A26；**C 的 Inventory 要監聽 `OnItemHotkeyPressed` 才有效果**） |
| `Combat/PlayerAttack.cs` | `OnHitResolved(HitInfo)`；🆕A28 `ReportSprayHit(HitInfo)`（只給 PlayerEffects） | ✅A28 開始觸發（近戰＋噴霧打中 BOSS） |
| 🆕 `Combat/HitFeedback.cs`、`Combat/CameraShake.cs`、🆕A28 `Combat/HitReaction.cs` | 見第 27 節 | ✅A28 可用 |
| `Boss/BossHealth.cs` | `MeleeDamage`、`CanTakeMeleeHit`、`DamageNumberPoint` | ✅ 可用 |
| `Boss/ClearableSmoke.cs` | `CountInRadius(center, radius)` | ✅ 可用 |
| 🆕 `Boss/BossHintDirector.cs` | 見第 28 節 | ✅A29 可用 |
| `Boss/SmokerNPC.cs` | 🆕A29 `SnuffDistance`（捏熄距離，唯讀） | ✅ 可用 |

### 誰要看哪幾節
| 組員 | 一定要看 | 參考 |
|---|---|---|
| B | 第 23 節（中斷 key）、24（序章）、**25（故事步驟序列，I5 定案）**、**26（拒絕分工）**、27（OnHitResolved、CameraShake）、30（環境對話、B 的類別）、31（流程） | 4（PhaseManager 改變）、12（道具取得畫面）、20（舊介面表） |
| C | 第 12 節（數字鍵、道具取得畫面）、23（中斷 key）、27（GameSettings、傷害數字）、28（動態提示）、**29（C 的 UI）**、30（環境對話資料）、31（流程） | 4（BOSS 血條改聽 OnPhaseChanged）、20（舊介面表）、32（數值） |

---

## 0. 共用型別 `Scripts/Core/GameTypes.cs`（擁有者：A）

```csharp
public enum GameState    { Opening, Playing, Paused, Ended }      // 不變
public enum OpeningRoute { None, AcceptSmoke, RefuseSmoke }        // 不變
public enum MonsterSize  { Small }                                 // I5 已刪除 Large（一般遊戲不再有大型菸怪）

// 🆕 遊戲階段（PhaseManager.CurrentPhase）
public enum GamePhase    { Opening, Tutorial, Phase1, Phase2, Phase3, Ending }

// 🆕 新手教學步驟（TutorialManager.CurrentStep）
public enum TutorialStep { None, SwitchView, Move, ApproachMonster, Attack, Done }

// 🆕 BOSS 狀態（BossController.State）
//   Inactive 還沒登場／Intro 登場動畫＋規則視窗／Sky 天上／Ground 地面
//   Final 菸全部捏熄後永久在地面／Defeated 被打倒（結局動畫）
public enum BossState    { Inactive, Intro, Sky, Ground, Final, Defeated }

// 🆕 傷害來源（玩家受傷、BOSS 受傷都用；給特效、音效、UI 判斷用）
public enum DamageSource { Exposure, SmokeRing, SmokeCannon, BossMelee, PlayerMelee, Spray, Dev }

// 🆕 菸怪群組（決定淨化值；B 的生成器設定給菸怪）
public enum MonsterGroup { Tutorial, Phase1, EventGap, StoryEvent }

// 🆕 可以被個別鎖住的玩家操作（新手教學用）
public enum PlayerAction { Move, Look, Jump, Run, ViewToggle, Attack, Interact, UseItem }

// 道具：A13 刪除舊道具，編號寫死不變（避免已存的資料對錯道具；2、4、5 是已刪除的舊道具）
public enum ItemType { NicotineGum = 0, NicotinePatch = 1, NicotineSpray = 3 }
//   NicotinePatch 尼古丁貼片｜NicotineGum 尼古丁口嚼錠｜NicotineSpray 尼古丁戒菸噴霧

// 🆕 使用道具的結果（PlayerEffects.TryUseItem 回傳）
public enum ItemUseResult {
    Consumed,      // 用掉了 → 背包要減 1（貼片、口嚼錠）
    UsedNotConsumed, // 有效果但不消耗（噴霧）
    NotYet,        // 第三階段前 → 已自動顯示「此道具將於第三階段使用」，不消耗
    OnCooldown,    // 噴霧冷卻中，不消耗
    Locked,        // 操作被鎖（新手教學、對話中），不消耗
    Failed         // 其他原因（例如沒有 PlayerEffects），不消耗
}

// 🆕 一句對話（B 的故事資料、C 的 DialogueUI 共用）
[Serializable] public struct DialogueLine {
    public string Speaker;   // 說話的人，例如「小男孩」；空字串 = 旁白
    [TextArea] public string Text;
}

/// 結算結果，由 ScoreCalculator 產生，ResultUI（C）讀取
public struct ScoreResult {
    public bool   IsWin;
    public float  RemainingHp;        // 計分用的 HP（勝利：打倒 BOSS 那一刻的 HP；失敗：當下 HP，正常是 0）
    public float  ClearTimeSeconds;   // 用時（秒）。意思從「花費秒數」變成「用時」，名稱不變
    // （A11 已刪除 RemainingSeconds）
    public float  SmokeSeconds;       // 待在煙霧裡的秒數（保留，C 可以決定要不要顯示）
    public float  HpScore;            // 0–100
    public float  TimeScore;          // 0–100（用時分，整數；失敗 0）
    public float  TotalScore;         // ✅A18 0–100，四捨五入到整數；失敗記 0（結算畫面顯示「—」）
    public string Grade;              // "S" "A" "B" "C" "D"（失敗固定 "D"）
    public string Title;              // ✅A18 頭銜：S 無菸守護者、A 清淨行動派、B 街頭淨化員、C 菸霧見習生、D 還在咳嗽中、失敗 被菸霧吞沒
    public bool   CanRetryFromPhase3; // ✅A18 失敗而且結束時在第三階段 → true（ResultUI 顯示「從第三階段重新挑戰」→ `RetryFromPhase3()`，✅A19）
    public GamePhase EndPhase;        // 🆕 結束時在哪個階段
}
```

### 🆕3.0 新增型別（A22 已建立）

```csharp
// 🆕3.0 故事事件的狀態（PhaseManager.GetStoryState）。環境對話、HUD、開發者工具讀取
public enum StoryState { NotStarted, Requested, Refused, InProgress, Completed }
//   NotStarted 還沒輪到｜Requested NPC 來求救、還沒回答｜Refused 拒絕中｜InProgress 接下、進行中｜Completed 完成

// 🆕3.0 小互動種類（MiniGameHost.Play）。編號寫死，只能往後加
public enum MiniGameType { Coloring = 0, WordRebuild = 1, PhotoAlbum = 2, AlbumFlip = 3 }
//   Coloring 全家福塗色｜WordRebuild 文字重組｜PhotoAlbum 金婚相簿（拖照片）
//   AlbumFlip 故事三第四幕：顯示整理好的相簿＋翻頁動畫＋那 4 句對話（不用玩家操作，DECISIONS 3.0-D4）

// 🆕3.0 動態提示（BossHintDirector ⇒ DynamicHintUI）。編號寫死，只能往後加
public enum BossHintId {
    BattleStart = 0,        // 開戰第 1 秒：頂端橫幅「熄滅所有人的菸，阻止大煙怪回血！」＋快捷欄閃光
    AttackWhileSmoking = 1, // 還有人抽菸時攻擊 BOSS：「煙霧還在供血，先去熄滅 NPC 手上的菸！」
    BossLanded = 2,         // BOSS 第一次降落：「大煙怪落地了！快靠近按左鍵攻擊！」
    HitBySmokeRing = 3,     // 被菸圈打中：「小心！閃避菸圈，被擊中會扣血！」
    SmokeZonesDense = 4,    // 煙霧區密集：「煙霧太濃了！按 [2] 嚼口嚼錠清除！」（文字待 C 依DECISIONS 3.0-D1 修改）＋[2] 閃光
    LowHp = 5,              // HP < 50%：「生命值過低！按 [1] 使用尼古丁貼片回血！」＋[1] 閃光
    AllSnuffed = 6          // 4 位 NPC 的菸全部熄滅：畫面中央紅字「煙霧來源已切斷！全力擊倒大煙怪！」
}
// GDD 8.3 九種裡另外兩種不是文字提示：
//   「靠近吸菸 NPC」→ BossHintDirector.OnNearbySmokerChanged（C24 畫 NPC 頭上的「[E] 連打熄菸」）
//   「第一次用噴霧攻擊 BOSS」→ 只有特效與傷害數字（B 的噴霧特效、C26 的傷害數字），不經過 BossHintDirector

// 🆕3.0 淨化進度增加的原因（GameManager.OnPurificationAdded）
public enum PurificationSource { Monster, StoryCompleted, Dev }

// 🆕3.0 NPC 頭上的圖示（C24 的 NpcStatusIcon.SetState；B 在故事流程中設定）
public enum NpcIconState { None, NeedsHelp, HasReward }

// 🆕3.0 一次命中的完整資訊（PlayerAttack.OnHitResolved）：近戰命中，以及（🆕A28）噴霧打中 BOSS
public struct HitInfo {
    public DamageSource Source;     // 🆕A28 PlayerMelee（近戰）或 Spray（噴霧，只會打到 BOSS）
    public IHittable Target;        // 打到誰
    public Component TargetComponent; // 同一個物件的 Component（拿 transform、GetComponent 用）
    public Vector3 Point;           // 命中位置（目標碰撞體上最靠近玩家的點）
    public Vector3 Direction;       // 揮擊方向（水平、已正規化）→ B 的擊退方向
    public float Damage;            // 菸怪：1（一下）；BOSS 近戰：BossHealth.MeleeDamage；噴霧：實際扣到的血；Blocked 時 0
    public bool IsBoss;             // 打到的是 BOSS
    public bool Blocked;            // 沒有效果：菸怪「無法消除」（拒絕中）、BOSS 在天上或還沒開戰
}

// 改變
public enum MonsterGroup { Tutorial, Phase1, EventGap, StoryEvent, Refusal }  // 🆕3.0 Refusal：拒絕期間補生成的菸怪（淨化 0、不算空檔清怪）
```
- `ScoreResult.Title` ✅A18 已填頭銜。結算資料的完整規則見第 16 節。
- `DamageSource.SmokeCannon` 保留不用。

---

## 1. 介面 `IHittable` `Scripts/Combat/IHittable.cs`（擁有者：A）

> 🆕3.0：`PlayerAttack.OnHitResolved(HitInfo)`（A28 起觸發）見第 27 節。

```csharp
public interface IHittable {
    /// 被近戰命中。hitCount 固定是 1（吸入劑已刪除）。
    void TakeHit(int hitCount);
}
```
- **B 的 SmokeMonster、A 的 BossHealth 實作這個介面。** PlayerAttack 只認這個介面。
- 實作的物件（或子物件）一定要有 Collider（可以是 Trigger）。

### `PlayerAttack` `Scripts/Combat/PlayerAttack.cs`（擁有者：A，掛在 Player 上）
| 成員 | 說明 |
|---|---|
| `IHittable CurrentTarget { get; }` | 不變 |
| `event Action<IHittable> OnTargetChanged` | 不變 |
| `event Action OnAttack` | 不變（B 接揮擊音效、動畫） |
| `event Action<IHittable, Vector3> OnHit` | 不變（B 接命中特效） |
| ~~`int HitCount`~~ | ✅A13 已刪除（每次命中固定 `TakeHit(1)`） |

- 判定範圍：前方 **90 度扇形**（Inspector `_angle`，已經是 90）。`PlayerController.IsActionAllowed(PlayerAction.Attack)` 為 false 時不能攻擊（新手教學前 3 步）。
- 對 BOSS：打到 BossHealth 時，每下傷害 = `BossHealth` 的 Inspector「近戰傷害」（預設 3）。BOSS 在天上時打不到。

### `TargetMarker`（擁有者：A）— 不變

### 🆕A13 介面 `IBossDamageable` `Scripts/Combat/IBossDamageable.cs`（擁有者：A）
```csharp
public interface IBossDamageable {
    void TakeDamage(float amount, DamageSource source);   // 噴霧：(7.5, DamageSource.Spray)
}
```
- **噴霧只認這個介面**（PlayerEffects 不直接依賴 BossHealth）。實作者：A14 的 `BossHealth`（DevTools 的 `FakeBoss` A14 已移除）。
- **小菸怪不要實作**（噴霧對小菸怪無效）。實作的物件（或子物件）要有 Collider（可以是 Trigger）。

---

## 2. 介面 `IInteractable` `Scripts/Interaction/IInteractable.cs`（擁有者：A）

```csharp
public interface IInteractable {
    string    InteractPrompt { get; }   // HUD 顯示的提示，例如「按 E 開啟寶箱」
    bool      CanInteract    { get; }   // 現在能不能互動
    Transform InteractPoint  { get; }   // 用來計算距離
    void      Interact();               // 玩家按 E 時呼叫
}
```
- 介面本身不變。**實作者改成：A 的 TreasureChest、A 的 SmokerNPC、B 的故事 NPC（求救 NPC、吸菸者）。**
- E 鍵統一用在：NPC 對話與接任務、故事互動（例如捏熄爸爸的菸蒂）、寶箱、第三階段捏熄菸蒂（QTE）。**只有 PlayerInteractor 讀 E。不使用 Q。**

### 🆕A13 可選介面 `IInteractCondition` `Scripts/Interaction/IInteractCondition.cs`（擁有者：A）
```csharp
public interface IInteractCondition {
    bool CanInteractFrom(Transform player);   // player = 玩家根物件（position 腳底、forward 角色面向）
}
```
- `IInteractable` **另外**實作這個時，PlayerInteractor 會多問一次；沒實作的物件照原本規則（**B 現有的 NPC 不用改**）。
- 用途：A16 的 SmokerNPC「面向它、前方 90 度、2 公尺內」。PlayerInteractor 本身的搜尋範圍是 2.5 公尺，條件只能**更嚴格**，不能更寬。

### 🆕A13 可選介面 `IQteInteractable` `Scripts/Interaction/IQteInteractable.cs`（擁有者：A）
```csharp
public interface IQteInteractable : IInteractable {
    bool IsQteActive { get; }    // QTE 進行中
    void RegisterQtePress();     // 【只給 PlayerInteractor】QTE 期間每按一次 E（不含開始的第一下）
}
```
- 流程：按 E → `Interact()`（目標自己開始 QTE、**第一下自己算**）→ `IsQteActive` 為 true → PlayerInteractor 進入 QTE 模式。
- QTE 模式：鎖定這個目標（不切換到別的目標）、用 key `"Qte"` 鎖住 `Move`、`Jump`（視角可以轉）、之後每次按 E 呼叫 `RegisterQtePress()`。
- `IsQteActive` 變回 false（成功、失敗、離開範圍，**由目標自己判定**）、目標被停用或刪除 → 結束 QTE 模式、解鎖移動、恢復正常找目標。
- 實作者：A16 的 SmokerNPC、DevTools 的 `FakeSmokerNPC`。

### `PlayerInteractor` `Scripts/Interaction/PlayerInteractor.cs`（擁有者：A，A13 完成）
| 成員 | 說明 |
|---|---|
| `IInteractable CurrentTarget { get; }` | 不變（QTE 期間固定是 QTE 目標） |
| `event Action<IInteractable> OnFocusChanged` | 不變（C 的「按 E」提示用） |
| `event Action<IInteractable> OnInteracted` | 玩家按 E 成功互動時（B 可接音效）。QTE 期間的連打不會觸發 |
| `bool IsInQte { get; }` | 正在 QTE 連打中。這段期間 E 鍵全部交給 QTE 目標，不會找其他目標 |
| 🆕A13 `IQteInteractable CurrentQteTarget { get; }` | 正在 QTE 的目標；沒有時 null |
| 🆕A13 `event Action<bool> OnQteModeChanged` | 進入（true）／離開（false）QTE 模式。C 可以用來把「按 E」提示換成「連打 E！」 |

- 目標選擇：範圍內（2.5 公尺）最近、`CanInteract` 為 true、通過 `IInteractCondition`（有實作的話）、沒被牆擋住。
- **沒有目標（提示消失、按 E 沒反應）的時機**：`PlayerController.IsActionAllowed(PlayerAction.Interact)` 為 false（控制鎖、新手教學、暫停）、GameManager「暫停計時」中（對話、過場、視窗）、遊戲結束（`Ended`）。QTE 期間遇到這些情況時，E 不會轉交，但 QTE 模式不會中斷（計時由目標自己決定）。

---

## 3. `GameManager` `Scripts/Core/GameManager.cs`（擁有者：A，A11 完成）

### 狀態與用時
| 成員 | 說明 |
|---|---|
| `static GameManager Instance` | |
| `GameState State { get; }` | 不變 |
| `float ElapsedTime { get; }` | **用時（秒）**。HUD 每幀直接讀，不另設事件 |
| `bool IsTimerPaused { get; }` | 目前有沒有任何系統申請「暫停計時」 |
| `void SetTimerPaused(string key, bool paused)` | **任何系統都可以申請暫停計時**，用自己的 key（例如 `"Dialogue"`、`"Teleport"`、`"BossIntro"`）。所有 key 都放開才繼續計時，不會互相覆蓋 |
| 🆕A11 `IReadOnlyCollection<string> TimerPauseKeys { get; }` | 【開發者工具用】目前申請暫停計時的 key |
| `void SetPaused(bool paused)` | 不變：Esc 暫停選單（`Time.timeScale = 0`） |
| `event Action<bool> OnPauseChanged` | 不變 |
| `event Action<bool> OnTimerPausedChanged` | 「暫停計時」狀態改變時 |
| `event Action OnRoundStarted` | **新手教學開始**（遊戲進入 Playing，HP、用時開始跑） |
| `event Action OnRunReset` | **新手教學結束、第一階段開始時**：用時歸零、HP 補滿、暴露值歸零、淨化歸零 |

**「暫停計時」期間不只停計時**：暴露值、HP（不扣也不回）、40 秒事件空檔、BOSS 行動都會一起停。用在：對話、「要幫忙嗎？」視窗、傳送淡入淡出、過場動畫（BOSS 登場、結局）、第三階段規則介紹視窗。

- **沒有倒數。時間到不會失敗；唯一的失敗條件是 HP 歸零。**
- 新手教學期間 HP 和用時**照算**；教學結束時 `OnRunReset`，全部重新計算（結算的用時 = 從第一階段開始）。
- 用時從 `OnRunReset` 開始到 **BOSS 被打倒為止**；結局動畫不算（GameManager 用 key `"BossDefeated"` 申請暫停計時，所以結局期間 HP、暴露值也不會變）。
- HP 歸零：教學以外的任何階段 → 失敗結算。**教學中 HP 歸零不結算**（A12 TutorialManager 補滿重來）；BOSS 被打倒之後也不再判定。

### 淨化進度（內部整數，1000 = 100%）
| 成員 | 說明 |
|---|---|
| `const int PurificationMax = 1000` | |
| 🆕A11 `const int Phase3PurificationUnits = 600` | 第三階段固定的淨化進度（60%） |
| `int PurificationUnits { get; }` | 0–1000 整數。**寶箱等判斷一律用這個** |
| `float PurificationProgress { get; }` | 0–100，給 UI 顯示（= Units ÷ 10） |
| 🆕A11 `bool IsPurificationLocked { get; }` | 第三階段、結局時 true：`AddPurification` 沒有作用 |
| `void AddPurification(int units)` | 加淨化（來源算 `Monster`）。只在 Playing、而且沒鎖住時有效；結果限制在 0–1000。🆕A24 **菸怪被擊敗改用 `AddMonsterPurification(Group)`** |
| ⚠️Obsolete `void AddPurificationProgress(float amount)` | 改用 `AddPurification(int)`；暫時會把 amount × 10 四捨五入後轉呼叫（B 的 SmokeMonster 還在用，B10 改完後 I3 刪除） |
| `event Action<float> OnProgressChanged` | 不變，參數 0–100 |
| 🆕A11 `void LockPurificationForPhase3()` | 【只給 PhaseManager】進入第三階段：淨化設為 600 並鎖住 |
| 🆕A11 `void NotifyBossDefeated()` | **【給 A14 的 BOSS 呼叫】BOSS 被打倒**：淨化設為 1000、停止用時、記下這時的 HP（勝利的血量分）。之後 PhaseManager 進入結局 |
| 🆕A11 `bool IsBossDefeated { get; }` | |

- **第三階段淨化進度不跟 BOSS 血量連動（A11 新決定，取代 GDD 4.6、8.1 的公式）**：進入第三階段時是 60%，整場 BOSS 戰都停在 60%（BOSS 回血也不會下降，菸怪等任何來源也不能改變）；BOSS 被打倒的那一刻才變 100%。戰鬥中的回饋看 BOSS 血條（C12）。GameManager **不監聽** `BossHealth.OnBossHpChanged`。
- 淨化到 1000 不會直接勝利；勝利流程見第 18 節 c。

### 結束、重新開始、重新挑戰
| 成員 | 說明 |
|---|---|
| `ScoreResult LastResult { get; }` | 不變 |
| `event Action<ScoreResult> OnGameEnded` | 勝利（結局動畫播完）或失敗（HP 歸零） |
| `void RestartToOpening()` | **C 的暫停選單／結算畫面「重新開始」呼叫** → 清除第三階段快照、重新載入 GameScene，回到開場選擇 |
| `void ReturnToMainMenu()` | **C 的暫停選單「返回主選單」呼叫** → 清除第三階段快照、載入 MainMenu |
| `bool CanRetryFromPhase3 { get; }` | ✅A18 結算時是否可以從第三階段重新挑戰：失敗、而且結束時在第三階段才是 true；遊戲沒結束時 false。和 `LastResult.CanRetryFromPhase3` 相同 |
| `void RetryFromPhase3()` | **C 的結算畫面按鈕呼叫**（✅A19）。只有遊戲結束、`CanRetryFromPhase3` 為 true 時有作用（其他時候只印 Log、什麼都不做）。流程見第 22 節 |
| `event Action OnPhase3Retry` | （✅A19）**已經**從第三階段起點開始時（場景已重新載入、HP 與道具已還原、玩家已在起點），緊接著進入第三階段。重新挑戰、開發者一開場就跳都會觸發。意思見第 22 節 |
| 🆕A19 `bool BeginFromPhase3Checkpoint(Phase3Snapshot s, float carriedElapsedTime)` | 【只給 PhaseManager】場景載入後套用第三階段起點，見第 22 節 |
| 🆕A19 `void DevStartFromPhase3()` | 【只給開發者工具】開場中直接跳到第三階段（預設快照、重新載入） |
| 🆕A30 `void DevReloadToPhase3(Phase3Snapshot fallback)` / `void DevReloadToJump(DevJumpTarget target)` | 【只給 A 的 PhaseManager 開發者跳關】任何狀態都可以：記下目的地 → 重新載入場景。用時接續（開場、教學中跳從 0 開始）。見第 22 節 |
| 🆕A30 `bool BeginFromDevJump(Phase3Snapshot state, float carriedElapsedTime, int purificationUnits, bool hasPose, Vector3 position, Quaternion rotation)` | 【只給 PhaseManager】場景載入後套用故事前／寶箱前的起點（Playing、用時、HP、暴露值 0、淨化、背包、玩家位置）。不觸發 `OnPhase3Retry`、`OnRoundStarted` |
| `void FinishWithVictory()` | 【只給 PhaseManager 用】結局動畫結束 → 勝利結算（BOSS 沒被打倒時無效） |
| `void BeginRun()` | 【只給 PhaseManager 用】新手教學開始 → 進入 Playing |
| `void ResetRunForPhase1()` | 【只給 PhaseManager 用】教學結束 → 用時、HP、暴露值、淨化重設 ⇒ `OnRunReset` |

- Esc 仍由 GameManager 讀。**B、C 不要自己 `SceneManager.LoadScene`**，一律呼叫上面兩個方法。
- 開發者用：`DevMode`（🆕A30：Inspector 勾了 devMode，**而且**在 Editor／Development Build 或正式版已按 Ctrl+Shift+F12 解鎖才是 true）、🆕A30 `IsDevModeChecked`、`static IsDevUnlocked`、`DevUnlock()`、`DevForceEnd(bool)`、🆕A11 `DevSetPurification(int)`、🆕A18 `ScoreResult DevPreviewVictoryScore()`（若現在勝利的預估，不改狀態）、🆕A18 `static string FormatResult(ScoreResult)`（一行文字，Console 用）；Inspector 🆕A18 `scoreSettings`（留空 = 預設值）；Inspector 🆕A11 `devAutoStart`（Off／Tutorial／Phase1，取代舊的 autoStartRound；場景有 RouteManager 時忽略）。
- ⚠️Obsolete `RemainingTime`：**暫時回傳用時**（讓 C 的舊 HUD 顯示往上數的時間），C10 改讀 `ElapsedTime` 後刪除。
- A11 已刪除：`RoundDuration`、`OnFinalMinute`、`StartRound()`、`DevSetRemainingTime()`。

### 🆕3.0 新增（A22 已可用）

> 中斷狀態（`IsInterrupted`／`SetInterrupted`／`OnInterruptChanged`／`InterruptKeys`）見第 23 節。

| 成員 | 說明 |
|---|---|
| 🆕3.0 `event Action<int, PurificationSource> OnPurificationAdded` | **淨化真的增加時**（被鎖住、加 0 不觸發）。參數：這次加了幾點、原因。**C26「淨化 +4%」飄字聽這個**（只顯示 `Monster`；+10% 要不要顯示由 C 決定）|
| 🆕3.0 `void AddPurification(int units, PurificationSource source)` | 【A 內部】PhaseManager 故事完成時用 `StoryCompleted`（✅A24） |
| 🆕A24 `int GetMonsterUnits(MonsterGroup group)` | **類別制**：某一類菸怪每隻給幾點。數值在 **GameManager 的 Inspector**：Tutorial 0、Phase1 40、EventGap 25、StoryEvent 0、Refusal 0 |
| 🆕A24 `void AddMonsterPurification(MonsterGroup group)` | **【B 的 SmokeMonster 被擊敗時呼叫】** 依類別加淨化（= `AddPurification(GetMonsterUnits(group), Monster)`）。菸怪本身不帶點數 |

- `ReturnToMainMenu()` 🆕3.0 也會呼叫 `RouteManager.ClearPrologueSeen()`（回主選單後再開始會重播序章，第 24 節）。

---

## 4. `PhaseManager` `Scripts/Core/PhaseManager.cs`（擁有者：A，A11 完成；A14 BOSS 串接完成；A15 拒絕幫忙完成）

### 🆕3.0 改變（先讀這段；下面舊內容和這段衝突時以這段為準）

#### 規則改變
- **故事完成制（A24）**：`ReportEventCompleted(n)` → `GameManager.AddPurification(100, StoryCompleted)`（Inspector `_storyCompletedUnits` = 100）→ 再開始空檔或給藏寶圖。
- 淨化總和檢查改成：第一階段 5 × 40 ＋ 空檔 4 × 25 ＋ 故事 3 × 100 = **600**。`GetMonsterUnits(StoryEvent, …)` 一律回傳 **0**（🆕I5：故事三阿公身旁的菸怪也取消，三段故事都沒有菸怪，DECISIONS 3.0-D33）；🆕3.0 `GetMonsterUnits(Refusal, …)` = 0。
- **空檔 20 秒**（`_eventGapSeconds` 40 → 20）；**清完提前**：`NotifyEventGapMonstersCleared()`（已存在，B 的 SmokeMonsterSpawner 在「這次空檔生成的 2 隻都被打倒」時呼叫）→ 立刻結束空檔、下一位 NPC 求救。空檔外呼叫會被忽略。
- **取消規則介紹視窗（✅A27）**：登場演出結束 → 直接開戰。`OnRulesIntroRequested`、`NotifyRulesIntroClosed()` 已在 **A21 刪除**。`OnBossFightStarted` **每場只觸發一次**（重複回報會被忽略）。
- **缺少的部分自動跳過（✅A27）**：沒有人監聽 `OnBossIntroRequested`（B16 接上前）→ Console 印「（BOSS 登場動畫 B16 尚未接上，已跳過）」並直接開戰；沒有人監聽 `ItemRewards.OnItemPresentRequested`（C19 接上前）→ 印「（道具取得畫面 C19 尚未接上，已跳過）」並直接往下。
- **重新挑戰時登場可以跳過（✅A27，DECISIONS 3.0-D17）**：重新挑戰照樣播登場動畫，但右下角顯示「按左鍵跳過」；第一次進入第三階段不能跳過。A 的 PhaseManager 讀左鍵（暫停選單開著時不算），跳過後鎖住操作一幀（key `"BossIntroSkip"`），避免這一下左鍵變成攻擊。✅A19 重新挑戰時 PhaseManager 呼叫 `StartPhase3(isRetry: true)`；開發者一開場就跳視為第一次進入（`isRetry: false`，不能跳過）。
- 拒絕只在故事二、三（index 1、2）：`ReportHelpRefused(0)` 照舊忽略。故事一的選項 B **B 不要呼叫** `ReportHelpRefused`（DECISIONS 3.0-R2）。

#### 新增成員
| 成員 | 說明 |
|---|---|
| 🆕3.0 `StoryState GetStoryState(int index)` | 故事 0／1／2 的狀態。**環境對話（B25）、HUD 用** |
| 🆕3.0 `bool IsStoryCompleted(int index)` | = `GetStoryState(index) == Completed` |
| 🆕3.0 `int CompletedStoryCount { get; }` | 已完成幾段（0–3） |
| 🆕3.0 `bool CanRefuse(int index)` | 這段故事能不能拒絕（index 1、2 → true）。B 決定要不要顯示拒絕結果用 |
| 🆕3.0 `event Action<int, StoryState> OnStoryStateChanged` | 任何一段故事狀態改變時。參數：編號、新狀態 → 環境對話重篩台詞 |
| 🆕3.0 `int StoryCompletedUnits { get; }` | 一段故事完成給幾點（100） |
| `NotifyEventGapMonstersCleared()` | 已存在，寫進文件：**只給 B 的 SmokeMonsterSpawner** |
| 🆕A27 `bool IsBossIntroSkippable { get; }` | 現在的登場動畫能不能按左鍵跳過（只有重新挑戰、登場播放中才是 true） |
| 🆕A27 `event Action<bool> OnBossIntroSkipHintChanged` | true 顯示／false 隱藏「按左鍵跳過」。**C 監聽，顯示在畫面右下角**。沒有人監聽時 A 暫時用 `TaskHint` 的 Toast 顯示（位置不在右下角） |
| 🆕A27 `event Action OnBossIntroSkipped` | 玩家按左鍵跳過登場（緊接著就是 `OnBossFightStarted`）。**B16 監聽**：立刻停止動畫、把 BOSS 和吸菸者放到動畫結束的位置、放開自己的 `"Cutscene"` 鎖與鏡頭。跳過時**不用**再呼叫 `NotifyBossIntroFinished()`（呼叫了也會被忽略） |

#### 給 B、C 的事件（改變處）
| 事件 | 3.0 |
|---|---|
| `OnStoryEventRequested(int)` | 不變：B 的 Director 開始第 n 段故事的步驟序列 |
| `OnEventGapStarted(int)`／`OnEventGapEnded(int)` | 不變（20 秒；提前清完時 `OnEventGapEnded` 一樣會觸發） |
| `OnHelpRefusedChanged(bool)`、`OnRefusalNpcLine(int, string)` | 不變（第 26 節） |
| `OnBossIntroRequested` | 不變：B16 登場動畫，**一監聽就一定要呼叫 `NotifyBossIntroFinished()`**（被玩家跳過時除外）。重新挑戰也會發出（可跳過） |
| 🆕A27 `OnBossIntroSkipped`、`OnBossIntroSkipHintChanged(bool)` | 見上方「新增成員」：B16 聽跳過、C 顯示「按左鍵跳過」 |
| `OnBossFightStarted` | 🆕3.0 意思改成「登場動畫結束、**直接開戰**」。**C 的 HotbarUI 滑入**、BossHintDirector 開始計時 |
| ~~`OnRulesIntroRequested`~~ | ✅ A21 已刪除 |
| `OnPhaseChanged(Phase3)` | 🆕3.0 **C 的 BOSS 血條改聽這個顯示**（GDD 8.2：登場動畫第 1 步就亮出血條）。不要聽 `OnBossIntroRequested`（一聽就要負責回報） |

> A22 狀態：新增成員已可用。✅A24：故事完成 +100、空檔 20 秒＋清完提前、類別制已生效。✅A27：取消規則視窗、缺少的步驟自動跳過、重新挑戰可跳過登場（✅A19 已接上；B16 登場動畫接上後才看得到「按左鍵跳過」）。
>
> 🆕A24 補充：
> - 空檔秒數的欄位改名為 **`_storyGapSeconds`**（預設 20）。舊欄位 `_eventGapSeconds` 在場景存的 40 會被忽略，不用改場景。
> - 菸怪淨化值**搬到 GameManager**（`GameManager.GetMonsterUnits`）；⚠️Obsolete `PhaseManager.GetMonsterUnits(group, index)`（轉呼叫 GameManager，I5 刪除）。
> - 每段故事完成只加一次（`bool[3]` 記錄）；重複回報、還沒接下就回報都會被忽略。開發者跳到第三階段時沒完成的故事不加分（淨化直接鎖 600）。
> - 🆕A24 `bool IsStoryRewarded(int index)`：【開發者工具用】這段故事是否已加過完成分。
> - 沒清完的空檔菸怪留在街上，空檔結束後打掉照樣 +25。
> - 總和檢查：GameManager 的 Phase1 × 5 ＋ EventGap × 2 × 2 ＋ 故事完成 100 × 3 ＋ StoryEvent × 3 = 600（不符合時 Console 黃色警告）。

### （以下為 2.x 內容）

整局流程的導演：教學 → 第一階段 → 三個事件 → 寶箱 → BOSS → 結局。和 GameManager 放在同一個物件上。
**GameScene 的 GameManager 物件上要掛 PhaseManager 和 TutorialManager（B 在 GameScene 加）。**

### 狀態
| 成員 | 說明 |
|---|---|
| `static PhaseManager Instance` | |
| `GamePhase CurrentPhase { get; }` | |
| `event Action<GamePhase> OnPhaseChanged` | HUD、小地圖、B 的菸怪生成、BOSS 都可以監聽 |
| 🆕A11 `event Action<int> OnPurificationMilestone` | 淨化第一次達到 20、60、100（%）時各觸發一次。參數：20／60／100 |
| 🆕A11 `bool HasReachedMilestone(int percent)` | 是否已經達到過（20／60／100） |
| `int CurrentEventIndex { get; }` | 目前（或剛完成的）故事事件 0、1、2；還沒到第二階段時 -1 |
| 🆕A11 `bool IsEventInProgress { get; }` | 目前的事件已經接下、正在進行 |
| `bool IsInEventGap { get; }` / `float EventGapRemaining { get; }` | 是否在 40 秒空檔、剩幾秒 |
| `bool IsHelpRefused { get; }` | 玩家目前是否拒絕幫忙中 |
| `float RefusalSmokeMultiplier { get; }` | **A15 決定煙霧不擴大，固定 1**（保留名稱） |
| 🆕A15 `bool IsWaitingRefusalLine { get; }` | 【開發者工具用】正在等 NPC 講完拒絕台詞 |
| 🆕A25 `float RefusalElapsedSeconds { get; }` | 【開發者工具用】這次拒絕已持續幾秒（中斷、暫停時不算；再拒絕不重算；沒拒絕時 0） |
| `bool HasTreasureMap { get; }` | 拿到藏寶圖了沒 |
| `int GetMonsterUnits(MonsterGroup group, int indexInGroup)` | **B 的生成器呼叫**：這隻菸怪要給多少淨化值（見第 21 節） |

### 給 B 的事件（A → B）
| 事件 | B 要做什麼 |
|---|---|
| `event Action<int> OnStoryEventRequested` | 參數：事件編號 0/1/2。**StoryEventDirector 讓那位 NPC 跑來求救** |
| `event Action<int> OnEventGapStarted` | 參數：空檔編號 0/1（事件一後、事件二後）。**B 在街上生成 2 隻空檔菸怪** |
| `event Action<int> OnEventGapEnded` | 40 秒到了（緊接著會發 `OnStoryEventRequested(下一個)`） |
| `event Action<bool> OnHelpRefusedChanged` | true = 開始拒絕（NPC 開始跟著玩家、菸怪外觀改「打不掉」）；false = 接下任務，恢復 |
| 🆕A15 `event Action<int, string> OnRefusalNpcLine` | 參數：事件編號、台詞。拒絕當下（**含再拒絕一次**）→ **B 讓跟著玩家的 NPC 說這句**，講完呼叫 `NotifyRefusalNpcLineFinished()`。⚠️ **一監聽就一定要回報**，不然警告文字不會出現；沒有人監聽時 PhaseManager 自己用 Toast 顯示台詞，3 秒後接著顯示警告 |
| `event Action OnTreasureMapObtained` | 小地圖顯示寶箱（C）、寶箱發光（B 可選） |
| `event Action OnBossIntroRequested` | **B 播 BOSS 登場動畫**（大煙怪衝上天、吸菸者散開）；進入第三階段時發出，重新挑戰時也會再發一次。⚠️A17 **一監聽就一定要呼叫 `NotifyBossIntroFinished()`** |
| ~~`event Action OnRulesIntroRequested`~~（✅ A21 已刪除） | （舊）**C 顯示第三階段規則介紹視窗**（B 呼叫 `NotifyBossIntroFinished()` 之後）。⚠️A17 **一監聽就一定要在關掉時呼叫 `NotifyRulesIntroClosed()`** |
| `event Action OnBossFightStarted` | 規則視窗關掉，BOSS 戰正式開始（緊接著 `BossController.StartFight()`） |
| `event Action OnEndingRequested` | BOSS 被打倒 → **B 播結局動畫**（遺言對話、綠色無煙城市）。🆕A14 **只要有人監聽，PhaseManager 就會等 `NotifyEndingFinished()` 才結算；沒有人監聽時直接勝利結算**（B17 接上之前） |

### 呼叫 PhaseManager 的方法
| 方法 | 誰呼叫 | 時機 |
|---|---|---|
| 🆕A11 `void BeginTutorialPhase()` | PhaseManager 自己（聽 `RouteManager.OnOpeningFinished(RefuseSmoke)`）；開發者自動開始 | 開場結束 → 新手教學。B **不用**呼叫 |
| 🆕A11 `void NotifyTutorialFinished()` | A12 的 TutorialManager（F1 也走 TutorialManager） | 教學菸怪被打倒 → 第一階段 |
| `void ReportEventAccepted(int index)` | B 的 Director | 事件一對話結束（強制）；事件二、三按「幫忙」；**拒絕後重新接受也是這個** |
| `void ReportHelpRefused(int index)` | B 的 Director | 事件二、三按「拒絕」（可以重複拒絕；事件一呼叫會被忽略） |
| 🆕A15 `void NotifyRefusalNpcLineFinished()` | B 的跟隨 NPC | 拒絕台詞講完 → PhaseManager 顯示警告文字（Toast）。只在拒絕中、等台詞時有效 |
| `void ReportEventCompleted(int index)` | B 的 Director | 給完道具、傳送回街道之後（要先接受過） |
| `void NotifyBossIntroFinished()` | B 的 BOSS 登場演出 | 登場動畫播完 → 直接開戰（`OnBossFightStarted`，A27）。只在第三階段登場中有效 |
| ~~`void NotifyRulesIntroClosed()`~~（✅ A21 已刪除） | （舊）C 的 RulesIntroWindow | 玩家點擊關掉視窗 → `OnBossFightStarted` → `BossController.StartFight()`。只在規則視窗顯示中有效 |
| `void NotifyEndingFinished()` | B 的結局演出 | 結局動畫播完 → 勝利結算（Ending 階段才有效） |
| `void EnterPhase3()` | 【只給 A 的 TreasureChest】 | 寶箱打開（第二階段、拿到藏寶圖後才有效，只有第一次有效） |
| 🆕A17 `bool DevPrepareTreasureChest()` | 【只給 A 的 DevTools】 | 補齊開寶箱條件（淨化 600、藏寶圖），只在第一、二階段有效；之後 DevTools 呼叫 `TreasureChest.Interact()` |
| `void DevJumpToPhase3()` / `void DevSetEventGapRemaining(float)` / 🆕A14 `void DevStartBossFight()` / 🆕A15 `void DevSetRefusal(bool)` / 🆕A21 `void DevJumpToStory(int)` / 🆕A30 `void DevJumpToTreasureChest()` | 【只給 A 的 DevTools】 | 開發者快捷鍵（`DevStartBossFight`：跳過登場與規則視窗，直接開始 BOSS 戰；`DevSetRefusal`：不檢查事件順序，直接開始／結束拒絕狀態，效果和真的拒絕相同，第三階段以前有效；`DevJumpToStory`（DevHotkeys Shift＋7／8／9）／`DevJumpToTreasureChest`（Shift＋0）／`DevJumpToPhase3`（Shift＋2）：🆕A30 **一律重新載入場景**再套用狀態（任何狀態都可以按，故事演出、對話、小遊戲中也不會留下殘局），狀態表見第 22 節；跳到故事後走正式的 `OnStoryEventRequested` 流程。**B 的 StoryEventDirector 不再自己讀 7／8／9，也不再呼叫 `DevSetRefusal`**） |

- 編號不對、順序不對（例如還沒接受就完成、空檔中回報）的呼叫會被忽略並在 Console 印黃色警告。

### 規則
- 第一階段：淨化 `PurificationUnits >= 200`（整數判斷）→ 進入 Phase2 → 任務提示「城市中還有很多需要幫助的人，快去看看吧！」→ `OnStoryEventRequested(0)`。
- 40 秒空檔（Inspector 可調）在暫停選單、「暫停計時」期間都會停。
- 拒絕：`IsHelpRefused`、`OnHelpRefusedChanged`。🆕A15 **沒有任務提示**（原本的「煙霧好像越來越濃了……」刪除，source `Refusal` 不再使用）。
- 🆕A15 拒絕幫忙（**全部由 A 處理，B12 不用寫計時**）：
  - `ReportHelpRefused(n)` → `SmokeSource.SetRefusalState(true)`（A25）：整張地圖的菸怪立刻無法消除。**煙霧半徑不擴大**
  - **暴露值**（ExposureSystem）：拒絕期間不管在不在煙霧裡，**全城每秒至少 +2、不會下降**（Inspector `_refusalRiseRate`）；在煙霧裡取煙霧速度與 +2 較大者（A25）。約 40 秒到 80（警示）、50 秒到 100（開始扣血）
  - **補生成菸怪**（🆕 `RefusalMonsterSpawner`，掛在 GameManager 物件上）：每 3 秒在玩家周圍 2–10 公尺生成 1 隻，最多 15 隻；用**透明度淡入**（0.8 秒）。數值都是 Inspector 參數
  - **台詞**：拒絕當下 ⇒ `OnRefusalNpcLine`（NPC 說「再這樣下去，整個城市都要被二手菸淹沒了啦……」）→ B 呼叫 `NotifyRefusalNpcLineFinished()` → `TaskHint.ShowToast("因為無情地拒絕幫忙，城市煙霧瀰漫……再這樣下去會有生命危險！", 4)`。文字是 PhaseManager 的 Inspector 欄位
  - 暫停選單、任何「暫停計時」（對話、「要幫忙嗎？」視窗、傳送…）期間：暴露值、補生成、台詞的備用計時都停
  - **再拒絕一次（對跟隨的 NPC 按 E 又按拒絕）**：暴露值、補生成繼續（不重新開始），**台詞與警告再出現一次**
  - `ReportEventAccepted(n)`、進入第三階段 → `SetRefusalState(false)`：所有菸怪可以消除；補生成的菸怪**停止冒煙、不能被打，淡出後刪除**；暴露值恢復一般規則
  - PhaseManager 的 `Awake`、`OnDestroy` 呼叫 `SmokeSource.ResetRefusalState()`：重新開始、重新挑戰、回主選單後不會殘留
- 事件三完成 → `HasTreasureMap = true`、`OnTreasureMapObtained`、任務提示「到吸菸室裡看看吧！」。
- 進入第三階段（`EnterPhase3`）：教學與三個事件視為完成 → `GameManager.LockPurificationForPhase3()`（60%）→ **第一次進入時存下快照**（第 22 節）→ 清掉 `Phase` 任務提示 → `OnPhaseChanged(Phase3)` → `BossController.BeginIntro()` → `OnBossIntroRequested`。
- BOSS 戰開場順序固定：登場（等 B 的 `NotifyBossIntroFinished`）→ 戰鬥。🆕A27 **3.0 沒有規則視窗**；沒有人監聽登場時自動跳過、直接開打（在同一幀完成）。有人監聽但沒有回報時仍會停在登場（開發者按 9）。
- BOSS 被打倒（`GameManager.NotifyBossDefeated()` → 淨化 100%）→ `OnPurificationMilestone(100)` → `OnPhaseChanged(Ending)` → `OnEndingRequested` → B 呼叫 `NotifyEndingFinished()` → 勝利結算。🆕A14 沒有人監聽 `OnEndingRequested` 時，直接勝利結算（之後 B17 加上結局動畫，**GameManager 與 PhaseManager 都不用改**）。

---

## 5. 🆕 `TutorialManager` `Scripts/Core/TutorialManager.cs`（擁有者：A，A12 完成）

| 成員 | 說明 |
|---|---|
| `static TutorialManager Instance` | |
| `TutorialStep CurrentStep { get; }` | |
| `bool IsActive { get; }` | |
| `event Action<TutorialStep> OnStepChanged` | **B 依步驟切換發光提示**（Move → 車庫外目標發光；ApproachMonster → 菸怪附近範圍發光；Attack → 菸怪發光） |
| `event Action OnTutorialFinished` | |
| `Transform MoveTarget { get; }` / `SmokeMonster TutorialMonster { get; }` | Inspector 指定（B 在 GameScene 拖進來）；B 的發光效果可以讀 |
| `void BeginTutorial()` | 【只給 PhaseManager】 |

| 步驟 | 任務提示 | 這一步解鎖 | 完成條件 |
|---|---|---|---|
| SwitchView | 按 V 鍵切換視角 | V（滑鼠視角全程可用） | 切換一次視角 |
| Move | 試著按 WASD 走走看看吧！ | WASD、空白（跳躍）、Shift（奔跑） | 走到 `MoveTarget` 半徑 1.5 公尺內【暫定】 |
| ApproachMonster | 試著走到小煙怪旁邊！ | — | 走到教學菸怪半徑 3 公尺內【暫定】 |
| Attack | 按下左鍵消滅菸怪！ | 左鍵 | 教學菸怪被擊敗 |
| Done | 消滅所有的煙怪吧！ | E、道具（全部解鎖） | → 呼叫 `PhaseManager.NotifyTutorialFinished()` → 進入 Phase1、`GameManager.OnRunReset` |

- 鎖定方式：`PlayerController.SetActionLocked(action, "Tutorial", true)`。教學沒解鎖的 E、道具、攻擊，B、C 不用自己判斷。已經教過的操作保持可用（第 2 步起仍可按 V）。
- 🆕A12 `bool DevCompleteTutorial()`【只給 A 的 DevTools】：走正式完成流程，沒打掉的教學菸怪會收起來；教學沒在進行時回傳 false。
- 🆕A12 **缺少場景物件時**（印黃色警告，不卡住）：沒有 `MoveTarget` → 第 2 步走 3 公尺就完成；沒有 `TutorialMonster` → 跳過第 3、4 步。
- 🆕V07（2026-12-16）**發光提示改成 A 的 V07 淨化發光**（第 34 節 `TutorialGlow`）：TutorialMarker.prefab 裡 B 的黃色圓柱 `TutorialMarkerVisual` 已在 A 的 Prefab 裡關掉（B 的檔案沒改），B 不用再做教學發光。
- 🆕A12 **發光提示**：Inspector `_markerPrefab` = `Prefabs/Tutorial/TutorialMarker.prefab`（A），裡面巢狀 `TutorialMarkerVisual.prefab`（B，暫時是半透明黃色圓柱，沒有碰撞體）。第 2 步放在 `MoveTarget`，第 3、4 步跟著教學菸怪。B 換外觀只改 Visual；要另加特效可聽 `OnStepChanged`。
- `MoveTarget` 請放在地面高度。
- 用開發者 `devAutoStart = Phase1` 跳過時，不會觸發 `OnTutorialFinished`，操作會照樣解鎖。
- **教學期間 HP 歸零不會進結算**：TutorialManager 讓 HP 補滿、暴露值歸零，玩家留在原地，**從當下那一步**繼續，並發出 `event Action OnTutorialRestarted`（B 可以重新播發光提示）。教學以外的階段 HP 歸零才進失敗結算。

---

## 6. 🆕 `TaskHint` 目前任務提示 `Scripts/Core/TaskHint.cs`（擁有者：A，static class）

HUD（C）顯示的「任務提示」唯一來源。A、B 的系統都用這裡更新，**C 只負責顯示**。

```csharp
public static class TaskHint {
    // 持續顯示的「目前任務」（疊起來：最後設定的顯示在上面，清掉後露出前一個）
    public static string CurrentTask { get; }
    public static event Action<string> OnTaskChanged;        // 參數：目前要顯示的文字；空字串 = 不顯示
    public static void SetTask(string source, string text);  // source：誰設的，例如 "Tutorial"、"Phase"、"StoryEvent"、"Boss"
    public static void ClearTask(string source);

    // 短暫提示（幾秒後自動消失），例如「此道具將於第三階段使用」
    public static event Action<string, float> OnToast;       // 參數：文字、顯示秒數
    public static void ShowToast(string text, float seconds = 2.5f);
}
```
- 重新載入場景時自動清空。
- 誰會設哪些文字見第 19 節。

---

## 7. `RouteManager` `Scripts/Core/RouteManager.cs`（擁有者：A）

| 成員 | 說明 |
|---|---|
| `OpeningRoute ChosenRoute` / `ChooseRoute(route)` / `NotifyOpeningFinished()` / `OnRouteChosen` / `OnOpeningFinished` | 不變 |
| ⚠️Obsolete `void NotifyPlayerLeftAlley()` | **A11 起不做任何事**（新流程不再用「走出死巷」開始）。I3 刪除 |

流程（改變處）：
- 路線 A：不變。B7 改成隨機一位路人演出，結束呼叫 `NotifyOpeningFinished()` → RouteManager 重新載入場景。
- 路線 B：**車庫門開好時就呼叫 `NotifyOpeningFinished()`**（A11 已在 B 的 OpeningSequence 改好，經 A、B 同意）→ RouteManager 恢復玩家控制 → PhaseManager 收到 `OnOpeningFinished(RefuseSmoke)` 開始新手教學。場景沒有 PhaseManager 時會印警告。
- ⚠️Obsolete `AlleyExitTrigger`：沒有作用了（GameScene 還掛著，B 在 GameScene 移除元件後，A 在 I3 刪檔）。A 的 Editor 選單已不再自動加這個元件。

### 🆕3.0 序章紀錄（A22 已可用；完整流程見第 24 節）

| 成員 | 說明 |
|---|---|
| 🆕3.0 `static bool HasSeenPrologue { get; }` | **這次開遊戲後看過序章與第一幕了沒**。static：**重新載入 GameScene 後還記得** |
| 🆕3.0 `static void MarkPrologueSeen()` | 【給 B 的 PrologueSequence】第一幕講完、要跳出接受／拒絕選擇的那一刻呼叫 |
| 🆕3.0 `static void ClearPrologueSeen()` | 【只給 GameManager】`ReturnToMainMenu()` 時清除；每次按 Play 也會清（`RuntimeInitializeOnLoadMethod`） |

| 情況 | `HasSeenPrologue` | B 的 PrologueSequence 要做的事 |
|---|---|---|
| 主選單 → 開始遊戲（第一次） | false | 播序章旁白 → 第一幕 → `MarkPrologueSeen()` → 選擇 |
| 接受路線暈倒 → 重新載入 | true | **直接跳到選擇**（不播序章、第一幕）|
| 結算／暫停選單「重新開始」 | true | **直接跳到選擇**（DECISIONS 3.0-D5）|
| 回主選單後再開始 | false（已清除） | 重播序章 |
| 從第三階段重新挑戰（`Phase3Checkpoint.IsRetryPending`） | — | 什麼都不播（現有規則） |

---

## 8. `PlayerController` `Scripts/Player/PlayerController.cs`（擁有者：A）

| 成員 | 說明 |
|---|---|
| `bool IsFirstPerson` / `OnViewModeChanged` | 不變 |
| `bool IsControlEnabled { get; }` | 沒有任何鎖、而且不在暫停中 |
| 🆕 `void SetControlLock(string key, bool locked)` | **用自己的 key 鎖住全部操作**並解鎖游標，例如 `"Dialogue"`、`"HelpPrompt"`、`"RulesIntro"`、`"Cutscene"`。所有 key 都放開才恢復，不會互相覆蓋 |
| `void SetControlEnabled(bool enabled)` | 保留（B、C 現有程式在用），等於 `SetControlLock("Default", !enabled)`。**新程式請用 key 版** |
| 🆕 `void SetActionLocked(PlayerAction action, string key, bool locked)` | 只鎖一種操作（新手教學、QTE 期間鎖移動） |
| 🆕 `bool IsActionAllowed(PlayerAction action)` | C 的背包切換／使用道具前先檢查 `UseItem` |
| 🆕 `void TeleportTo(Vector3 position, Quaternion rotation)` | **B 的 StoryTeleporter 用**：瞬間移動玩家（CharacterController 不能直接改 position） |
| 🆕 `void SetCameraOverride(Transform cameraPoint)` / `void ClearCameraOverride()` | **B 的過場動畫用**：Main Camera 改跟著指定的點，不用再把 PlayerController 停用 |
| `SetSpeedModifier` / `RemoveSpeedModifier` | 不變 |
| 🆕ANI01 `bool IsGrounded { get; }` | 角色控制器啟用中而且站在地上（動畫用，只讀） |
| 🆕ANI01 `Vector3 HorizontalVelocity { get; }` | 上一幀實際的水平速度（公尺／秒，y = 0）；控制器停用時為 0 |
| 🆕ANI01 `float MoveSpeed { get; }` / `float RunMultiplier { get; }` | Inspector 的走路速度、跑步倍率（只讀） |
| 🆕ANI01 `event Action OnJumped` | 起跳那一幀 ⇒ 玩家跳躍動畫 |

---

## 9. `PlayerHealth` `Scripts/Player/PlayerHealth.cs`（擁有者：A）

| 成員 | 說明 |
|---|---|
| `CurrentHp` / `MaxHp` / `OnHpChanged` / `OnDied` | 不變 |
| `void TakeDamage(float amount)` | 不變（來源視為 `Exposure`） |
| 🆕 `void TakeDamage(float amount, DamageSource source)` | BOSS 攻擊用 |
| 🆕 `event Action<float, DamageSource> OnDamaged` | 參數：扣多少、來源 → B 受擊特效、C 受傷紅框 |
| `void Heal(float amount)` | 不變（尼古丁貼片 +30 用；EscortNPC 已刪除） |
| 🆕 `void ResetHp(float hp)` | 【只給 GameManager、TutorialManager；🆕A30 A 的 DevHotkeys Shift+4／5／6 也用（最低 1）】教學結束／教學中歸零補滿、重新挑戰恢復快照（也會清掉「已死亡」狀態） |
| 🆕A14 `bool DevInvincible { get; set; }` | 【只給 A 的 DevTools】玩家無敵：所有傷害都不扣（含暴露值 100 的扣血）。只有開發者模式下能設成 true |

- 「暫停計時」期間不扣也不回。

---

## 10. `ExposureSystem` `Scripts/Player/ExposureSystem.cs`（擁有者：A）

| 成員 | 說明 |
|---|---|
| `Exposure` / `VisualExposure` / `IsWarning` / `IsMaxed` / `SmokeSeconds` / 三個事件 | 不變（`VisualExposure` 現在永遠等於 `Exposure`） |
| 🆕 `void ResetExposure()` | 【只給 GameManager、TutorialManager、StoryEventDirector】教學結束、教學中 HP 歸零、重新挑戰、傳送到故事地點（3.0-D55） |
| ~~`RiseMultiplier`、`IsVisualSuppressed`~~ | ✅A13 已刪除 |
| 🆕A15 `float RefusalRiseRate { get; }` / `bool IsRefusalRising { get; }` | 拒絕幫忙期間全城的每秒上升量（Inspector `_refusalRiseRate`，預設 2）／現在是否拒絕中（開發者工具用） |
| 🆕A25 `float CurrentRate { get; }` / `bool IsInSmoke { get; }` | 【開發者工具用】上一次計算時的每秒變化量（停止計算時 0）／玩家是否在正在冒煙的煙霧範圍內 |

- 「暫停計時」（中斷狀態）與 Esc 暫停期間暴露值不變。
- 🆕A15／A25 拒絕幫忙期間（**只看 `PhaseManager.IsHelpRefused`，ExposureSystem 自己不判斷**）：
  - 不在煙霧裡：**全城每秒 +2**，不會自然下降（約 40 秒到 80 警示、50 秒到 100 開始扣血）
  - 在煙霧裡：取「煙霧上升速度」和「+2」**比較大的那個**（不加總，和多個來源取最大一致；A25，2026-12-10 A 決定）
  - 再拒絕一次：繼續累積；接受幫忙：從目前數值照一般規則變化（不歸零）
- `SmokeSeconds` 仍然只算真的在煙霧範圍內的秒數。

---

## 11. `SmokeSource` `Scripts/Monsters/SmokeSource.cs`（擁有者：A，A15 完成）

> 🆕3.0：拒絕機制的完整分工見第 26 節。煙霧範圍擴大取消，`PhaseManager.RefusalSmokeMultiplier` ⚠️Obsolete；`RefusalMonsterSpawner` 生成的菸怪 3.0 起 `Group = Refusal`（淨化 0，A25）。補生成距離 2–10 公尺、最多 15 隻。

| 成員 | 說明 |
|---|---|
| `static IReadOnlyList<SmokeSource> All` | 不變 |
| `float Radius { get; set; }` | **讀取 = 實際半徑** = `BaseRadius` × `RadiusMultiplier` × 所有 key 倍率相乘（拒絕倍率 A25 起永遠 1，拒絕時**不會變大**）。**ExposureSystem、Gizmos 都用這個**；設定 = 設基本半徑（相容舊程式） |
| `float BaseRadius { get; set; }` | Inspector 的基本半徑。小菸怪、吸菸 NPC 4；BOSS 7 |
| `float RadiusMultiplier { get; set; }` | Inspector 上這個來源自己的倍率，預設 1。**程式要改倍率請用下面的 key 版**，避免互相覆蓋 |
| 🆕A15 `void SetRadiusModifier(string key, float multiplier)` / `void RemoveRadiusModifier(string key)` | 用自己的 key 加倍率（和 `PlayerController.SetSpeedModifier` 一樣），多個 key **相乘**、不會互相覆蓋。會影響暴露值，**加新的 key 前先問 A** |
| 🆕A15 `event Action<float> OnRadiusChanged` | 這個來源的**實際半徑**改變時（參數：新的實際半徑）。**B 用「實際半徑 ÷ `BaseRadius`」縮放煙霧粒子**。剛出生時不觸發（請在 Start 讀一次 `Radius`）；停用期間變了的話，重新啟用時補發 |
| `bool AffectedByRefusal { get; set; }` | **菸怪是 true**。🆕A15 同一個物件上有 `SmokeMonster` 時，SmokeSource 的 Awake **自動設成 true**（B 自己設也可以）；開場朋友、吸菸 NPC、BOSS、煙霧區是 false（預設） |
| `bool IsIndestructible { get; }` | 拒絕幫忙中而且 `AffectedByRefusal` → true。**B 的 SmokeMonster.TakeHit 看到 true 就不算這一下** |
| `static bool RefusalActive { get; }` | 是否拒絕中（PhaseManager 同步過來的副本，菸怪判斷「無法消除」用） |
| ~~`static float RefusalMultiplier { get; }`~~ | ⚠️A25 Obsolete：永遠 1。I7 刪除 |
| `static event Action<bool> OnRefusalStateChanged` | 開始（true）／結束（false）拒絕時。B 換「打不掉」的外觀用。**static 事件：OnDisable 一定要取消監聽** |
| 🆕A25 `static void SetRefusalState(bool active)` | 【只給 PhaseManager】開始／結束「全圖菸怪無法消除」，狀態有變時觸發 `OnRefusalStateChanged`。煙霧半徑不變 |
| ~~`static void SetRefusalState(bool active, float multiplier)`~~ | ⚠️A25 Obsolete：`multiplier` 被忽略，效果同上。I7 刪除 |
| 🆕A15 `static void ResetRefusalState()` | 【只給 PhaseManager】換場景時清回初始值，**不觸發事件** |
| `bool IsEmitting { get; set; }` | 不變 |

- 掛在：開場朋友、每一隻菸怪、吸菸 NPC、BOSS、天上菸圈落地的煙霧區。
- 🆕A15 **「無法消除」只影響菸怪**（`AffectedByRefusal`）。拒絕中才生成的菸怪，一出生就無法消除（每次讀取時才算，不用另外處理）。拒絕時煙霧半徑不擴大（A25：倍率在程式裡固定 1，舊介面 Obsolete）；key 倍率與 `OnRadiusChanged` 保留給之後的機制。

### 🆕A15 `RefusalMonsterSpawner` `Scripts/Core/RefusalMonsterSpawner.cs`（擁有者：A）
| 成員 | 說明 |
|---|---|
| `static RefusalMonsterSpawner Instance` | |
| `int ActiveCount { get; }` / `int MaxMonsters { get; }` / `float NextSpawnRemaining { get; }` | 開發者工具用 |

- **B 在 GameScene 的 GameManager 物件上加這個元件**，把 `SmokeMonster_Small.prefab` 拖進「菸怪 Prefab」。
- 生成位置：玩家周圍隨機（依面積平均），往下打射線找地面；高度差 > 1.5 公尺（屋頂）、周圍 0.6 公尺有東西、和玩家之間有牆 → 換位置，試 10 次都不行就這次不生成。
- 淡入淡出：遊戲執行中把**這隻菸怪的材質複製一份、暫時切成透明**，調 `_BaseColor`（或 `_Color`、`_TintColor`）的透明度；淡入完成**換回 B 原本的材質**。B 的 Prefab、材質檔不會被修改。⚠️ B 要換菸怪的初始外觀（例如「打不掉」的材質）請在 **Awake／OnEnable** 換，不要在 Start 換（淡入開始時會記下當時的材質，淡入結束換回去）。
- 補生成的菸怪就是一般的 B 菸怪（`SmokeMonster.All` 也看得到）；接下任務後淡出刪除，**不會被打倒，不加淨化**（B12 的 `IsIndestructible` 檢查完成後才成立）。
- Scene 視窗 Gizmos：灰色 = 實際半徑（無法消除時偏紅）；選取時橘色 = 實際半徑、淡藍色 = 基本半徑（兩者不同時才畫）。

---

## 12. `PlayerEffects` `Scripts/Player/PlayerEffects.cs`（擁有者：A，A13 完成；掛在 Player 上）

| 成員 | 說明 |
|---|---|
| `ItemUseResult TryUseItem(ItemType type)` | **只有 C 的背包呼叫**（右鍵、🆕A26 數字鍵都走這裡）。回傳 `Consumed` 時背包減 1；其他結果不要扣（噴霧回傳 `UsedNotConsumed`） |
| `float SprayCooldown { get; }` / `float SprayCooldownRemaining { get; }` | C 的背包顯示噴霧冷卻（剩餘 ÷ 總秒數） |
| 🆕A13 `bool IsPhase3ItemAvailable { get; }` | 貼片、口嚼錠現在能不能用（= 第三階段）。C 可以把圖示變灰 |
| 🆕A13 `float GumClearRadius { get; }` | 口嚼錠清除半徑 |
| `event Action<ItemType> OnItemUsed` | 道具成功使用（B 特效、音效）。🆕V12：貼片的特效（身上光點＋畫面邊緣綠光）改由 A 的 `PurifyFxSpawner` 播放，✅B 的 `ItemVfxFeedback` 貼片綠球已由 A 代改刪除（2026-12-16，「HP 回復 +30」提示保留） |
| 🆕A13 `event Action<ItemType, ItemUseResult, string> OnItemUseRejected` | 沒用成功（不消耗）。參數：道具、結果、原因文字。給音效、背包抖動用；**畫面文字不用 C 顯示**（見下表） |
| `event Action<Vector3, Vector3, bool> OnSprayFired` | 參數：起點（玩家胸口）、終點（打中的點或最遠距離）、有沒有打到 BOSS → ~~B 播噴霧特效~~ 🆕V11：噴霧特效改由 A 的 `PurifyFxSpawner` 播放（瓶口噴出白色淨化霧），✅B 的 `ItemVfxFeedback` 噴霧光束與命中光球已由 A 代改刪除（2026-12-16，準星保留；口嚼錠波紋也已刪除，改由 A 的 V13 播放） |
| 🆕A13 `event Action<Vector3, float, int> OnGumUsed` | 參數：中心（玩家腳底）、半徑、清掉幾個 |
| ~~`ApplyItem`、`OnEffectStarted`、`OnEffectEnded`~~ | ✅A13 已刪除 |

| 道具 | 效果 | 限制 |
|---|---|---|
| 尼古丁貼片 | `PlayerHealth.Heal(30)`（不超過上限） | 只能在第三階段；一次；**滿血時不能用**（不消耗） |
| 尼古丁口嚼錠 | `ClearableSmoke.ClearInRadius(玩家位置, 15)`：清除 15 公尺內（3D 距離）所有 BOSS 煙霧區（A14 起**不清菸圈**） | 只能在第三階段；一次 |
| 尼古丁戒菸噴霧 | 從**鏡頭中央**射線瞬間判定（最遠 50 公尺【暫定，A16-1 從 30 改】）；最先碰到 `IBossDamageable` → `TakeDamage(7.5, Spray)` | 無次數限制；冷卻 1.5 秒；不限階段（拿到時已經是第三階段） |

- 噴霧射線：**穿過**玩家自己、不是 BOSS 的 Trigger、小菸怪（`IHittable`）；碰到其他實心物件（牆）就停下。
- 第三階段 = `PhaseManager.CurrentPhase == Phase3`。
- 使用結果與提示：

| 情況 | 回傳 | 畫面提示 | 背包 |
|---|---|---|---|
| 操作被鎖（教學、對話、暫停）、「暫停計時」中、🆕A26 不是 Playing（遊戲結束、開場） | `Locked` | 無 | 不扣 |
| 第三階段前用貼片／口嚼錠 | `NotYet` | **PlayerEffects 自己** `TaskHint.ShowToast("此道具將於第三階段使用")`（🆕A26 改文字；C 不用另外顯示） | 不扣 |
| 噴霧冷卻中 | `OnCooldown` | 無（背包 UI 顯示冷卻） | 不扣 |
| 滿血時用貼片 | `Failed` | **PlayerEffects 自己** `TaskHint.ShowToast("HP 已經是滿的")` | 不扣 |
| 其他失敗（例如找不到攝影機） | `Failed` | 無 | 不扣 |
| 貼片、口嚼錠成功 | `Consumed` | — | **減 1** |
| 噴霧成功（有沒有打中都算） | `UsedNotConsumed` | — | 不扣 |

- 所有數值都是 Inspector 參數：回血量、口嚼錠半徑、噴霧傷害、冷卻、射程、提示文字。

### 🆕 `ItemRewards` `Scripts/Core/ItemRewards.cs`（擁有者：A，static class）
給道具的統一入口，避免 A、B 的程式直接依賴 C 的背包。
```csharp
public static class ItemRewards {
    public static event Action<ItemType> OnItemGranted;  // C 的 Inventory 監聽，收到就加進背包
    public static void Grant(ItemType type);             // B 的故事事件（貼片、口嚼錠）、A 的寶箱（噴霧）呼叫
}
```

### 🆕3.0 數字鍵、道具取得畫面

#### `PlayerEffects`（擁有者：A，✅A26 完成）新增
| 成員 | 說明 |
|---|---|
| 🆕3.0 數字鍵 1／2／3 | **只有 PlayerEffects 讀**（1 貼片、2 口嚼錠、3 噴霧；GDD 附錄 B.1）。條件和右鍵相同：`State == Playing`、`Time.timeScale > 0`、`IsActionAllowed(UseItem)`、沒有中斷。條件不成立 → 沒有效果、不跳提示。🆕A26 **只有開發者模式（GameManager 勾 devMode）按住 Shift 時**數字鍵才不算道具（Shift + 1／2／3 是開發者鍵，DECISIONS 3.0-D6）；一般遊玩時邊按左 Shift 奔跑邊按數字鍵照樣能用 |
| 🆕3.0 `event Action<ItemType> OnItemHotkeyPressed` | **按下 1／2／3、而且上一列條件成立時**。⚠️ **C 的 Inventory 監聽**：數量 0 → 不做事（GDD 7.4）；否則選中那一格並呼叫 `TryUseSelected()`（內部呼叫 `TryUseItem(type)`，回傳 `Consumed` 才減 1，和右鍵同一個函式）。這樣 A 不用依賴 C 的類別，也不會有兩個地方扣數量。沒有人監聽時 A 印一次黃色警告，數字鍵沒有效果 |
| 🆕3.0 `bool IsItemUsable(ItemType type)` | **不看數量**，現在按下去會不會成功（階段、鎖、冷卻、貼片滿血）→ HotbarUI 決定半透明 |
| 🆕A26 `int NearbySmokeZoneCount { get; }` | 玩家 `GumClearRadius`（15 公尺）內的煙霧區數量（= `ClearableSmoke.CountInRadius(玩家位置, GumClearRadius)`）→ HotbarUI [2] `> 0` 時微亮（DECISIONS 3.0-D1：看**煙霧區**、不看菸圈） |
| 🆕A26 `bool HasHotkeyListener { get; }` | 有沒有人監聽 `OnItemHotkeyPressed`（DevOverlay 顯示 C 接上了沒有） |
| 🆕A26 `void DevPressHotkey(ItemType)`、`string LastHotkeyText` | 【只給 A 的 DevTools】開發者鍵 6／7／8 模擬按 1／2／3（走同一條路，背包會扣） |
| 提示文字 | 第三階段前：「第三階段才能使用」→ 🆕3.0「**此道具將於第三階段使用**」（Inspector；🆕A26 欄位改名 `_phase3OnlyMessage`，Prefab 裡的舊文字自動忽略） |

**🆕A26 單一使用路徑**（數字鍵和滾輪＋右鍵扣的是同一個數量）：
```
數字鍵 1／2／3 ─[A PlayerEffects 檢查條件]⇒ OnItemHotkeyPressed(type) ─[C Inventory：數量 > 0？選中那一格]─┐
滾輪切換 ＋ 右鍵 ─[C Inventory 檢查條件]──────────────────────────────────────────────┤
                                                                               ↓
                                     C Inventory.TryUseSelected() → A PlayerEffects.TryUseItem(type)
                                       （檢查 → 套用效果 → 回傳結果）⇒ OnItemUsed／OnItemUseRejected(原因文字)
                                     回傳 Consumed → Inventory 減 1 ⇒ OnInventoryChanged（UI 更新）
```

**🆕A26 C23 快捷欄的資料來源一覽**（都不另存副本）：
| 要顯示的 | 讀哪裡 |
|---|---|
| 各道具數量 | `Inventory.GetCount(type)`、`OnInventoryChanged`（C） |
| 現在能不能用（半透明） | `PlayerEffects.IsItemUsable(type)`（每幀讀） |
| 噴霧冷卻轉圈 | `PlayerEffects.SprayCooldownRemaining / SprayCooldown` |
| [2] 附近有煙霧區 → 微亮 | `PlayerEffects.NearbySmokeZoneCount > 0` |
| [1] HP < 60% → 綠光 | `PlayerHealth.CurrentHp / MaxHp`、`OnHpChanged`（60% 放 HotbarUI 的 Inspector） |
| 🆕A21 目前滾輪選到的格子 → 黃色外框＋放大 1.08 倍 | `Inventory.SelectedItem`（C；顏色放 HotbarUI 的 `SelectedOutlineColor`） |
| 用成功／沒用成功（附原因文字） | `PlayerEffects.OnItemUsed(type)`／`OnItemUseRejected(type, result, reason)` |

#### `ItemRewards`（擁有者：A）新增
```csharp
public static class ItemRewards {
    public static event Action<ItemType> OnItemGranted;                     // 不變：C 的背包加 1
    public static void Grant(ItemType type);                                // 不變：只加背包、不顯示畫面（開發者工具用）
    // 🆕3.0 加進背包＋顯示道具取得畫面；畫面關掉才呼叫 onClosed。沒有人顯示畫面（C19 接上前）時立刻呼叫 onClosed
    public static void Grant(ItemType type, Action onClosed);
    public static event Action<ItemType, Action> OnItemPresentRequested;    // 🆕3.0 C 的 ItemAcquiredUI 監聽；⚠️ 一監聽就一定要在關掉時呼叫那個 Action
}
```
- B 的故事 `GiveItem` 步驟、A 的寶箱都用 `Grant(type, onClosed)`；B **不用直接呼叫** ItemAcquiredUI。
- 🆕3.0 寶箱順序（A27）：打開 → `OnChestOpened` → `Grant(NicotineSpray, 關掉後 →)` `PhaseManager.EnterPhase3()`（GDD 6.7：先看道具取得畫面，再 BOSS 登場；快照照樣有噴霧）。

> A22 狀態：`Grant(type, onClosed)`、`OnItemPresentRequested` 已可用。

---

## 13. 🆕 `TreasureChest` `Scripts/Interaction/TreasureChest.cs`（擁有者：A，A17 完成）

實作 `IInteractable`。放在吸菸室旁（A 做 Prefab，B 放進 GameScene）。**不可以沿用 C 的 ChestController**。

### 🆕A17 Prefab 結構與擁有者（`Assets/_Project/Prefabs/Chest/`）
```
TreasureChest.prefab（A）              TreasureChest
 ├ InteractPoint（A）                  計算互動距離（離地 0.5 公尺）
 └ VisualRoot（A）                     BoxCollider（1.2 × 0.8 × 0.8，實心）；拿到藏寶圖前整個隱藏
    └ TreasureChestVisual.prefab（B） 巢狀 Prefab：外觀與開箱動畫（暫時是棕色方塊，沒有碰撞體）
```
- 建立方式：A 的選單 `Tools/Smokee/A - A17 建立寶箱 Prefab`。**B 的 Visual Prefab 已經存在時不會被覆蓋**。
- **B 換外觀只打開 `TreasureChestVisual.prefab`**；B13／I4 把 `TreasureChest.prefab` 放到 GameScene 吸菸室旁。場景裡只能有一個寶箱。
- Visual 在拿到藏寶圖前是停用的：Visual 上的腳本請用 `GetComponentInParent<TreasureChest>()` 取得寶箱，在 **OnEnable** 監聽事件、OnDisable 取消，並讀 `IsOpened`（true = 直接顯示打開的樣子）。
- 🆕A27 打開寶箱 → 噴霧加進背包 → **道具取得畫面（C19）關掉後**才進入第三階段；C19 還沒接上時同一幀進入（沒有登場演出時 BOSS 戰立刻開始），開箱動畫會和它重疊。

| 成員 | 說明 |
|---|---|
| `static TreasureChest Instance` | |
| `bool IsRevealed { get; }` | 拿到藏寶圖了沒（= `PhaseManager.HasTreasureMap`）→ **C 的小地圖顯示寶箱** |
| `bool IsOpened { get; }` | |
| `event Action OnChestRevealed` | 寶箱出現（B 可以播出現特效）。這時 `IsOpened` 為 true = 直接顯示打開的樣子 |
| `event Action OnChestOpened` | **玩家打開寶箱時**（B 開箱動畫、音效）。開發者跳關、重新挑戰不會觸發 |
| `event Action OnChestLocked` | 淨化不足、按 E 被擋時 |
| `CanInteract` | 拿到藏寶圖、而且還沒開過 |
| `Interact()` | 淨化 `PurificationUnits < 600`（整數判斷）→ `TaskHint.ShowToast("路上好像還有還沒消除的煙怪")`，之後可以再試；≥ 600 → 標記已打開 → `OnChestOpened` → 🆕A27 `ItemRewards.Grant(NicotineSpray, 關掉後 →)` `PhaseManager.EnterPhase3()`（**順序固定**：噴霧先進背包，快照裡才有噴霧；畫面關掉時已經不在第二階段就不再進入）。只能打開一次 |

- **拿到藏寶圖之前寶箱不存在**：Inspector 的 `_visualRoot`（寶箱模型與碰撞體，放在子物件）一開始隱藏，看不到、碰不到、也不能按 E；`OnTreasureMapObtained` 時才顯示。腳本本身掛在根物件、一直啟用（這樣 `Instance` 一直找得到）。
- 🆕A17 第三階段不是從寶箱進入時（開發者跳關、重新挑戰），寶箱直接 `IsRevealed`、`IsOpened` 都是 true，不能互動。
- 場景裡沒有背包時：流程照走，噴霧沒有加進背包（`ItemRewards` 印黃色警告）。

---

## 14. 🆕 BOSS `Scripts/Boss/`（擁有者：A，A14 地面版完成、A16 天上與最終局面；外觀、特效由 B 依事件播放）

### 🆕A14 Prefab 結構與擁有者（`Assets/_Project/Prefabs/Boss/`）
```
Boss.prefab（A）              BossController、BossHealth、BossAttack、SmokeSource（半徑 7）、CapsuleCollider（高 4、半徑 1，實心）
 ├ RingMuzzle（A）            菸圈發射點（離地 2 公尺）
 └ BossVisual.prefab（B）     巢狀 Prefab：模型、動畫、粒子（暫時是灰色膠囊，沒有碰撞體）
SmokeRing.prefab（A）         BossSmokeRing（沒有碰撞體，用程式判定命中）
 └ SmokeRingVisual.prefab（B）巢狀 Prefab：菸圈外觀（暫時是扁球，直徑 1.6 = 命中半徑 0.8；+Z 是飛行方向）
🆕A16 SmokeZone.prefab（A）   BossSmokeZone、SmokeSource（半徑 3、不受拒絕影響；沒有碰撞體）
 └ SmokeZoneVisual.prefab（B）巢狀 Prefab：煙霧區外觀（暫時是深灰色扁圓盤，直徑 6）
```
- 建立方式：A 的選單 `Tools/Smokee/A - A14 建立 BOSS Prefab`；🆕A16 煙霧區用 `Tools/Smokee/A - A16 建立煙霧區 Prefab`（同時接到現有 Boss.prefab 的 BossAttack）。**B 的 Visual Prefab 已經存在時不會被覆蓋**。
- **B 換外觀：只打開 `BossVisual.prefab`、`SmokeRingVisual.prefab`**，刪掉暫時的膠囊／球，放模型、Animator、粒子。不要改 `Boss.prefab`、`SmokeRing.prefab`；Visual 裡不要放碰撞體以外的邏輯，也不要放會擋住玩家的碰撞體（BOSS 的碰撞體在根物件）。
- **BOSS 的移動（起飛、降落、天上高度）由 A 的 BossController 控制根物件**；🆕A16 **根物件不縮放**：B 依 `OnSizeLevelChanged`／`SizeScale` 縮放 `BossVisual`，A 讓根物件的碰撞體與 `RingMuzzle` 跟著 `SizeScale` 縮小（噴霧、近戰打得到的範圍和外觀一致）。B 只做模型、動畫、粒子，依事件播放。
- BOSS 在 GameScene 的位置由 B13 決定（B 把 `Boss.prefab` 拖進 GameScene，並把地面位置的空物件拖進 BossController 的 `_groundPoint`；留空 = 原地）。**場景裡只能有一個 BOSS。**
- BOSS 戰開始前 BOSS 一直在場景裡、看得到（A14 不隱藏）；要不要在登場前藏起來由 B 的登場演出決定。

### `BossController`
| 成員 | 說明 |
|---|---|
| `static BossController Instance` | |
| `BossState State { get; }` | Inactive → Intro → Ground／Sky → Final → Defeated |
| `event Action<BossState> OnStateChanged` | **B 播起飛、降落、最終局面、倒下的動畫** |
| `int SizeLevel { get; }` | 0–3：血量 > 75% 第 0 級、> 50% 第 1 級、> 25% 第 2 級、其他第 3 級（飛得更低、體型更小）。🆕A16 **回血超過門檻會升回去** |
| `event Action<int> OnSizeLevelChanged` | 參數：新等級。**B 把 BossVisual 縮放成 `SizeScale`**、播縮小特效 |
| 🆕A16 `float SizeScale { get; }` | 目前等級的體型倍率 1／0.85／0.7／0.55【暫定】 |
| 🆕A16 `float CurrentHeight { get; }` / `float TargetHeight { get; }` / `bool IsMovingVertically { get; }` | 目前離地面點的高度／要去的高度（地面 0、天上 12／10／8／6）／是否正在起飛、降落、換高度 |
| 🆕A16 `void DevToggleSkyGround()` | 【只給 A 的 DevTools】立刻切換地面／天上（需要 devMode） |
| `float StateTimeRemaining { get; }` | 地面、天上還剩幾秒切換（B 可做預告特效）；其他狀態 0 |
| `void BeginIntro()` | 【只給 PhaseManager】進入第三階段時：Inactive → Intro |
| `void StartFight()` | 【只給 PhaseManager】🆕A27 登場動畫結束（或被跳過、沒有登場）後：移到 `_groundPoint`（有設定的話）、開始冒煙、任務提示「捏熄吸菸者的菸，打倒大煙怪！」→ 🆕A16 **Sky**（從地面起飛）。只在 Intro 有效 |

- **Inactive、Intro：不攻擊、不受傷、不冒煙**（SmokeSource.IsEmitting = false）。
- 🆕A16 開打先在天上；**天上 12 秒 ⇄ 地面 8 秒**輪流。狀態在**開始移動時**就切換（起飛瞬間近戰就打不到），起飛、降落、天上換高度都用 1.5 秒【暫定，`_flyDuration`】平滑移動；停留時間包含移動時間。天上的位置 = 目前水平位置正上方 `_skyHeights[等級]` 公尺。
- 🆕A28 **天上會到處飛**（DECISIONS 3.0-D30～D32）：在移動範圍內、離玩家 25 公尺內隨機挑目標點，以 4 公尺／秒水平飛過去；路線被建築擋住就不挑，飛行中撞到就換方向（**不穿過建築，也不從建築上方飛過**，所以降落處一定是空地）。平常面向飛行方向，**發射菸圈前 0.8 秒轉向玩家**；天上菸圈間隔改 4 秒（BossAttack `_skyRingInterval`，地面仍 2.6 秒）。**降落前先飛回原點**（原點 = 開戰位置，也就是 `_groundPoint`）：天上時間到時維持 **Sky** 狀態，以 8 公尺／秒照原路飛回原點（記錄天上每段直線的起點，回程從最接近原點、直線過得去的點走；完全回不去才穿過去並印警告），到了才降落並切換成 Ground（地面 8 秒從這時起算，所以天上時間會多出回程秒數）；捏熄所有菸蒂時立刻進入 **Final**，一樣先飛回原點再降落，回程中不揮拳。**落地後不走動**（被打退就停在新位置，下次降落再回原點）。
- 🆕A28 **移動範圍**：自動找場景裡名叫 **`PlayAreaWalls`** 的物件（B 的 GameScene 四面牆），用它所有碰撞體圍出的長方形往內縮 5 公尺；Inspector `_moveAreaRoot` 可手動指定；都找不到時用開戰位置半徑 12 公尺（TestScene_A）。地面高度固定在開戰時的高度（假設地面是平的）。
- 🆕A28 `void ApplyKnockback(Vector3 offset)`：【只給 A 的 HitReaction】BOSS 被打中後退（不穿過建築、不超出範圍、不彈回）。
- 🆕A28 `bool IsReturningHome`：正在飛回原點（BossAttack 這段期間不揮拳；B 想做回程特效可以讀）。
- 🆕A28 `string DevMovementText`：開發者工具顯示移動範圍、目標點、是否撞到、回原點中。開發者鍵 **G**（天上 → 地面）改成「開始飛回原點，到了才降落」。
- 🆕A16 BOSS 在天上時，自己的 7 公尺煙霧（`SmokeSource`，3D 距離）**碰不到地面上的玩家**；天上的威脅是菸圈與煙霧區（A 決定，維持現狀）。
- 🆕A16 被打倒時停在當下的高度（倒下演出由 B 的結局處理）。
- 在地面、🆕A16 天上時根物件**水平轉向玩家**（Inspector `_turnSpeed`，預設每秒 360 度）；開打前、被打倒後、暫停中不轉。B 的模型跟著根物件轉，模型的正面請朝 +Z。
- 🆕A16-2 **捏熄最後一位吸菸 NPC 的那一下**（`SmokerNPC.OnAnySnuffed` 而且 `SmokingCount == 0`，BOSS 在地面或天上）：狀態立刻變成 `Final`，在天上就用 1.5 秒降到地面；之後永久在地面、不切換、不回血、不吐菸圈、改物理攻擊、轉向玩家；自己的 7 公尺煙霧停掉（3.0-D56）；任務提示「打倒大煙怪！」。已經飛出去的菸圈、煙霧區保留到自然消失。場景裡一開始就沒有吸菸 NPC 時**不會**進入 Final。
- **打倒時（BossHealth 歸零）的順序**：`BossAttack.StopAndClearAll()`（停止攻擊、移除場上菸圈，不觸發口嚼錠特效）→ 停止冒煙 → 清掉 `Boss` 任務提示 → `OnStateChanged(Defeated)` → `GameManager.NotifyBossDefeated()`。
- 遊戲暫停（Esc）、「暫停計時」中：BOSS 的狀態計時、吐菸圈、菸圈飛行全部停止（菸圈停在空中）。
- 重新挑戰會重新載入場景，BOSS 本來就是全新的（`Inactive`、滿血），**不用**監聽 `OnPhase3Retry`（✅A19）。

### `BossHealth`（實作 `IHittable`、🆕A14 `IBossDamageable`）
| 成員 | 說明 |
|---|---|
| `static BossHealth Instance` | |
| `float CurrentHp { get; }` / `float MaxHp { get; }` | 預設 150 |
| `bool IsDefeated { get; }` | |
| `event Action<float, float> OnBossHpChanged` | 參數：目前、最大 → **C 的 BOSS 血條**（受傷、回血都會觸發；淨化進度不跟血量連動） |
| `event Action<float, DamageSource> OnBossDamaged` | 參數：實際扣掉的血量、來源（`PlayerMelee` 近戰／`Spray` 噴霧／`Dev`）→ B 依來源播不同的受擊特效 |
| `event Action OnBossDefeated` | 血量歸零時一次（C 血條隱藏；後續由 BossController 處理） |
| `void TakeDamage(float amount, DamageSource source)` | 噴霧 `(7.5, Spray)`（數值在 PlayerEffects）、開發者工具 |
| `TakeHit(int)` | 近戰：每下 Inspector `_meleeDamage`（預設 3），來源 `PlayerMelee`；BOSS 在天上時無效 |
| 🆕A14 `void Heal(float amount)` | 回血（不超過上限）。自動回血使用 |
| 🆕A16 `float RegenPerSecond { get; }` | 目前每秒回多少（開發者工具用） |

- **不受傷的時機**：BOSS 狀態是 Inactive／Intro／Defeated、遊戲不是 Playing、「暫停計時」中。
- 回血（🆕A16 完成）：地面 = 抽菸人數 × 1／秒；天上 = 1 + 抽菸人數 × 1／秒；Final 不回血。**每 1 秒結算一次**（依當下的狀態與抽菸人數），不超過最大血量；暫停中計時停住。

### `BossAttack`
| 成員 | 說明 |
|---|---|
| `event Action<Vector3, Vector3> OnSmokeRingFired` | 參數：起點、方向（已正規化）。**每吐一個菸圈觸發**（地面；A16 起天上也是）→ B 特效、音效 |
| 🆕A14 `int ActiveRingCount { get; }` | 場上還在飛的菸圈數量（開發者工具用） |
| 🆕A14 `float SmokeRingCooldownRemaining { get; }` | 距離下一個菸圈幾秒（開發者工具用） |
| 🆕A14 `void StopAndClearAll()` | 【只給 BossController】打倒時移除場上所有菸圈 |
| ✅A16 已刪除 `OnCannonFired` / `OnCannonLanded` | A14 決定菸炮取消（改成天上也吐菸圈） |
| 🆕A16 `event Action<Vector3, float, float> OnSmokeZoneSpawned` | 天上的菸圈落地、留下煙霧區時。參數：位置、半徑、存在秒數 → B 落地特效、音效 |
| 🆕A16 `int ActiveZoneCount { get; }` | 場上的煙霧區數量（開發者工具用） |
| `event Action OnMeleeWindup` / `event Action<bool> OnMeleeSwing` | 物理攻擊：預備動作開始、揮下（參數：有沒有打中）→ B 動畫 |
| 🆕A16 `bool IsMeleeWindingUp` / `float MeleeCooldownRemaining` / `float MeleeRange` | 開發者工具用 |
| `int ClearSmokeInRadius(Vector3 center, float radius)` | A13 起等於 `ClearableSmoke.ClearInRadius`（保留相容） |

- 🆕A16-2 物理攻擊（Final）：**降落完成後**才開始；冷卻好了、玩家在 BOSS 中心**水平 3 公尺內** → 預備 0.6 秒（`OnMeleeWindup`）→ 揮下（`OnMeleeSwing`），**揮下那一刻玩家還在 3 公尺內才打中**，扣 10 HP（`DamageSource.BossMelee`）；揮下到下一次揮下最快 3 秒。
- 小菸圈（A14）：BOSS 在地面、🆕A16 天上時，進入狀態 2 秒後吐第一個，之後每 2 秒一個。發射點 `RingMuzzle`，**朝「發射當下」玩家胸口（腳底往上 1 公尺）直線飛，不追蹤**。
- 🆕A14 **菸圈和菸炮是同一種東西**：BOSS 在天上也吐同一種菸圈（同樣 8 HP、每 2 秒，從天上的高度斜斜往下飛）；🆕A16 **天上吐的菸圈落到地面（朝上的面）時留下 3 秒煙霧區**（`BossSmokeZone`，是煙霧來源、可被口嚼錠清除）。打中玩家、撞牆、飛超過存在時間（10 秒）都不留煙霧區。
- 🆕A16 BOSS 被打倒時 `StopAndClearAll()` 也移除場上的煙霧區（不播口嚼錠特效）。
- 菸圈、煙霧區是 A 的小腳本（`BossSmokeRing`、A16 的 `BossSmokeZone`，同資料夾）＋ Prefab。**B 只換 Visual Prefab**。
- **只有煙霧區實作 `IClearableSmoke`**（A16）；A14 決定菸圈不實作（口嚼錠不能清除菸圈）。

### 🆕A14 `BossSmokeRing` `Scripts/Boss/BossSmokeRing.cs`（擁有者：A；**不**實作 `IClearableSmoke`）
| 成員 | 說明 |
|---|---|
| `void Launch(Vector3 direction, float speed, float damage, float lifetime, float hitRadius, Transform owner, LayerMask obstacleMask, Action<Vector3> onLandedOnGround, Action<BossSmokeRing> onEnded)` | 【只給 BossAttack】發射。🆕A16 `onLandedOnGround`：落到地面時呼叫（參數：落點），null = 不留煙霧區 |
| `void Despawn()` | 【只給 BossAttack】直接移除（BOSS 被打倒） |

- 命中玩家（命中半徑 0.8 內碰到玩家的 CharacterController）→ `PlayerHealth.TakeDamage(8, DamageSource.SmokeRing)` → 消失。
- 撞到牆、地面等實心物件（Trigger、BOSS 自己、玩家不算）→ 消失；超過存在時間（🆕A16 10 秒）→ 消失。吸菸 NPC 等實心物件也會擋住菸圈。
- **菸圈本身不是煙霧來源**（不增加暴露值），**口嚼錠也不能清除菸圈**。
- 不使用物件池（場上最多約 5 個，直接生成、刪除）。

### 🆕A13 口嚼錠清除：`IClearableSmoke` ＋ `ClearableSmoke`（`Scripts/Boss/`，擁有者：A）
```csharp
public interface IClearableSmoke {
    Vector3 SmokePosition { get; }   // 判斷在不在範圍內
    void    ClearSmoke();            // 被清除：自己消失（Destroy 或停用）
}
public static class ClearableSmoke {
    public static IReadOnlyList<IClearableSmoke> All { get; }
    public static event Action<Vector3, float> OnCleared;   // 參數：中心、半徑 → B 的清除特效（範圍內沒東西也會觸發）
    public static event Action<Vector3> OnSmokeCleared;     // 🆕V13 每清掉一個煙霧區觸發一次（在 OnCleared 之前）。參數：煙霧區位置 → A 的 V13 白色光點
    public static void Register(IClearableSmoke smoke);     // 出生時（OnEnable）
    public static void Unregister(IClearableSmoke smoke);   // 消失時（OnDisable）
    public static int  ClearInRadius(Vector3 center, float radius); // 【只給 PlayerEffects、BossAttack】回傳清掉幾個
}
```
- 實作者：🆕A16 `BossSmokeZone`、DevTools 的 `FakeSmokeRing`（模擬煙霧區，測試口嚼錠半徑用，保留）。**A14 決定 `BossSmokeRing` 不實作**（口嚼錠不能清除菸圈）。

### 🆕3.0 新增（A22 已可用）

- `BossHealth` 🆕3.0 `MeleeDamage`、`CanTakeMeleeHit`、`DamageNumberPoint`：見第 27 節。
#### `ClearableSmoke`（擁有者：A）新增
| 成員 | 說明 |
|---|---|
| 🆕3.0 `static int CountInRadius(Vector3 center, float radius)` | 範圍內有幾個可清除的煙霧區（不清除）→ HotbarUI 的 [2] 微亮、BossHintDirector 的「煙霧區密集」|

---

## 15. 🆕 `SmokerNPC` `Scripts/Boss/SmokerNPC.cs`（擁有者：A，🆕A16-2 完成）

> 🆕3.0：QTE 改成 **2 秒內連打 8 次**（程式預設已是 8；4 個 Prefab 的 Inspector 值 A20 確認）。靠近提示「[E] 連打熄菸」由 `BossHintDirector.OnNearbySmokerChanged` 通知 C（第 28 節）。

第三階段街上的 4 位吸菸者（爸爸、北友會兩位朋友、阿公）。實作 `IQteInteractable`、`IInteractCondition`，身上有 `SmokeSource`（半徑 4、不受拒絕影響）。**和第二階段故事裡的 NPC 是不同物件**。

| 成員 | 說明 |
|---|---|
| `static IReadOnlyList<SmokerNPC> All` | **C 的小地圖**顯示吸菸 NPC（藏起來的也在裡面，🆕A16 請看 `IsVisible`） |
| `static int SmokingCount { get; }` | 還在抽菸的人數（BOSS 回血用） |
| `static event Action<int> OnSmokingCountChanged` | 開始抽菸、被捏熄時。參數：目前人數 |
| `bool IsSmoking { get; }` | 小地圖圖示：false = 熄滅（或還沒開始） |
| 🆕A16 `bool IsSnuffed { get; }` | 已經被捏熄（永遠不能再抽） |
| 🆕A16 `bool IsVisible { get; }` | 第一、二階段藏起來時 false（看不到、碰不到、不冒煙）。**小地圖只顯示 true 的** |
| `event Action<SmokerNPC> OnSnuffed` / `static event Action<SmokerNPC> OnAnySnuffed` | 被捏熄 → B 熄菸特效、C 小地圖、A 的 BossController 判斷最終局面。static 事件：OnDisable 一定要取消監聽 |
| 🆕A16 `event Action<SmokerNPC> OnBeganSmoking` | 開始抽菸 → B 點菸、拿菸動畫 |
| `string DisplayName { get; }` | 例如「阿公」 |
| 🆕A16 `Transform StreetPoint { get; }` | 第三階段站的位置（Inspector `_streetPoint`，B13 設定；留空 = NPC 原本的位置） |
| `CanInteract` | 正在抽菸、看得到、BOSS 在地面或天上 |
| `CanInteractFrom(Transform player)` | 實作 `IInteractCondition`：玩家面向它（角色前方 90 度）且 2 公尺內（水平距離） |
| `IsQteActive` | 實作 `IQteInteractable`：`ActiveQte == this` |
| `Interact()` | 開始 QTE（這一下算第 1 下） |
| 🆕A16 `void Appear()` | 【只給 PhaseManager】進入第三階段時：放到 `StreetPoint`、出現（還不抽菸） |
| `void BeginSmoking()` | 【只給 PhaseManager】BOSS 戰正式開始時：放回 `StreetPoint`、開始抽菸（冒煙）。已捏熄的不會再抽 |
| `void RegisterQtePress()` | 【只給 PlayerInteractor】QTE 期間每按一次 E |
| 🆕A16 `void DevSnuff()` | 【只給 A 的 DevTools】直接捏熄（QTE 中就當作成功），需要 devMode |

- Inspector `_hiddenUntilPhase3`（預設勾選）：第一、二階段藏起來（關掉根物件的碰撞體、所有子物件）。
- 🆕A16 **B16 預留接口**：現在進入第三階段時直接出現在 `StreetPoint`。B16 的登場演出（`OnBossIntroRequested`）可以移動 NPC 的根物件（從吸菸室跑到 `StreetPoint`）；BOSS 戰開始時 A 會再把他放回 `StreetPoint` 一次，確保位置正確。
- 🆕A16 Prefab（`Assets/_Project/Prefabs/Smokers/`）：`SmokerNPC_Dad／FriendA／FriendB／Grandpa.prefab`（A：SmokerNPC、SmokeSource、膠囊碰撞體）裡巢狀 **`SmokerNPCVisual_○○.prefab`（B）**；建立方式 `Tools/Smokee/A - A16 建立吸菸 NPC Prefab`。B 只改 Visual，不要加碰撞體或邏輯腳本。

### QTE（連打 E）
| 成員 | 說明 |
|---|---|
| `static SmokerNPC ActiveQte { get; }` | 正在 QTE 的那位；沒有時 null |
| `int QtePresses { get; }` / `int QteRequired { get; }` | 已按幾下／要幾下（5） |
| `float QteTimeRemaining { get; }` / `float QteDuration { get; }` | 剩幾秒／總共幾秒（2）。**剩餘時間請每幀讀這個**（沒有每幀的事件） |
| `static event Action<SmokerNPC> OnQteStarted` | **C 的 QteBarUI 顯示** |
| 🆕A16 `static event Action<SmokerNPC, int, int> OnQteProgress` | 每按一下 E（包含開始的第一下）。參數：NPC、已按幾下、總共幾下 → QteBarUI 更新進度 |
| `static event Action<SmokerNPC, bool> OnQteEnded` | 參數：是否成功 → QteBarUI 隱藏 |

- 第一下 E 開始 QTE 並算 1 下；QTE 期間不能移動、可以轉視角；被 BOSS 打中不中斷。
- 🆕A16 **失敗**（進度歸零、可以馬上重試）：超過時間、**玩家離開範圍或沒有面向 NPC**（轉視角轉開也算）、BOSS 戰不在進行（被打倒、遊戲結束）、NPC 被停用。暫停中、「暫停計時」中倒數停住。
- E 鍵由 PlayerInteractor 讀，透過 `IQteInteractable.RegisterQtePress()` 交給正在 QTE 的 NPC（第 2 節）。**C 只負責顯示，不讀 E。**
- QTE 期間鎖移動由 PlayerInteractor 負責（key `"Qte"`），SmokerNPC 不用自己鎖。

### 🆕D01 手上的香菸 `HeldCigarette` `Scripts/Interaction/HeldCigarette.cs`（擁有者：A，2026-12-14）
掛在 `Assets/_Project/Prefabs/Items/Item_Cigarette.prefab` 的根物件上（`Tools/Smokee/A - D01-D05 建立道具模型` 自動加上）。吸菸者手上的香菸一律放 `Item_Cigarette`，物件名稱 `HeldCigarette`。

| 成員 | 說明 |
|---|---|
| `static void DropAllUnder(Transform root)` | 讓 `root` 底下（包含隱藏中的）所有手上的香菸掉到地上：離開手、約 0.5 秒落到腳邊地面、轉成平躺，落地後換成 `Item_CigaretteButt` 留在地上。`root` 是 null 時不做事 |
| `void Drop()` | 只讓這一支掉落。重複呼叫只有第一次有效 |
| 🆕V14 `static event Action<HeldCigarette, Transform, Vector3> OnAnyDropped` | 任何一支香菸**開始掉落的那一刻**（還在手上）。參數：這支香菸、原本的父物件（手）、菸頭的世界座標。捏熄、吸菸者走開、玩家暈倒都會觸發 → A 的 V14 只在捏熄通知的同一幀使用 |
| 🆕V14 `Vector3 TipPosition { get; }` | 菸頭的世界座標（`Item_Cigarette` 子物件 `SmokePoint`；找不到時用香菸本身的位置） |

- 呼叫的地方：A 的 `SmokerNPC.Snuff()`（第三階段捏熄）；B 的 `StoryLocationController` 停止煙霧時（`PlaySceneAction` 與舊的結局演出，`smokerNPC`、`secondaryNPC` 都會掉，A 代改）。
- Inspector：`_buttPrefab`（菸蒂 Prefab）、`_fallDuration`（0.5 秒）、`_forwardOffset`（往前 0.25 公尺）、`_groundSearchDistance`（往下找地面 5 公尺）。
- 只有外觀演出：菸蒂沒有碰撞體，不影響暴露值、淨化進度。地面用往下的射線找（略過 Trigger 與拿著香菸的人）。
- 放香菸的位置：`SmokerNPCVisual_○○.prefab`（B）與 GameScene 的 `NPC_Father`、`NPC_Friend a`、`NPC_Friend b`、`NPC_Grandpa`、車庫 `SmokingNPC`，由 `Tools/Smokee/A - D01 …` 兩個選單放好。**B 換 NPC 正式模型時，把 `HeldCigarette` 移到新模型的手上，不要刪掉**（掉落要靠它）。

---

## 16. `ScoreCalculator` `Scripts/Core/ScoreCalculator.cs`（擁有者：A，A11 用時分、✅A18 頭銜與結算資料）

```csharp
public static class ScoreCalculator {
    // 用預設數值（= ScoreSettings 的預設值）
    public static ScoreResult Calculate(bool isWin, float hp, float maxHp,
                                        float elapsedSeconds, float smokeSeconds);
    // 🆕A18 指定數值設定；settings 為 null 時用預設值
    public static ScoreResult Calculate(bool isWin, float hp, float maxHp,
                                        float elapsedSeconds, float smokeSeconds, ScoreSettings settings);
}

// 🆕A18 Scripts/Core/ScoreSettings.cs（ScriptableObject，Create → Smokee → Score Settings）
public class ScoreSettings : ScriptableObject {
    float HpWeight; float TimeWeight;                                   // 0.6／0.4
    float FullScoreSeconds; float PenaltyStepSeconds; float PenaltyPerStep; // 480／30／10
    int GradeSMin; int GradeAMin; int GradeBMin; int GradeCMin;         // 90／80／70／60
    string GetTitle(bool isWin, string grade);                         // 頭銜文字（Inspector 可改）
}
```
- **ScoreCalculator 不讀計時器、不讀 PlayerHealth**：用時與計分用的 HP 一律由呼叫的人傳入。GameManager 結算時傳入用時與 HP：✅A19 用時是**跨重新挑戰累計**的值（重新挑戰時從失敗那一刻接續）；勝利的 HP = 打倒 BOSS 那一刻的 HP（打倒後這一局就結束，所以就是「最後一次打倒 BOSS 時的 HP」）。`CanRetryFromPhase3`、`EndPhase` 由 GameManager 填。
- GameManager Inspector 的 `scoreSettings` 留空 = 用預設值（不用改場景也能運作）；A20 調數值時建立設定檔並拖進去。
- 總分 = 血量分 × 0.6 + 用時分 × 0.4，**四捨五入到整數（.5 進位）後再評等第**（A18，例：89.8 → 90 → S；89.44 → 89 → A）。
- 血量分 = HP ÷ 最大 HP × 100（不四捨五入）。
- 用時分（A11 決定）：≤ 480 秒 100；超過的部分**依秒數比例扣**：100 − 超過秒數 ÷ 30 × 10，**四捨五入到整數（剛好 .5 一律進位）**，最低 0；失敗局 0。
  例：8:01 → 100、8:05 → 98、8:15 → 95、8:16.5 → 95、8:29 → 90、10:00 → 60、12:58 → 1、12:59 → 0。
- 等第：S ≥ 90、A ≥ 80、B ≥ 70、C ≥ 60、D < 60（**剛好在門檻上 = 拿到該等第**）。
- 失敗（A18 決定）：用時分 0、**總分記 0**、等第 D、頭銜「被菸霧吞沒」；**C 的結算畫面總分顯示「—」**（看 `IsWin`）。第一二階段失敗與第三階段失敗分數規則相同，只差 `CanRetryFromPhase3`。
- 結算資料怎麼交給 C14：`GameManager.OnGameEnded(ScoreResult)`（遊戲結束時一次），錯過事件時讀 `GameManager.LastResult`（`State == Ended`）。結算時用時已停止（狀態 Ended 不再累加）。
- C14 顯示：勝敗、用時、剩餘血量、總分（失敗「—」）、等第、頭銜；`CanRetryFromPhase3` 為 true 顯示「從第三階段重新挑戰」；勝利後可前往 Credit（GDD 10.6）。
- 測試：Unity 選單 `Tools/Dev/Run Score Checks`（23 個案例，含頭銜、門檻、小數四捨五入、失敗）。開發者鍵 **N 直接勝利結算、M 讓 HP 歸零（正式失敗流程）**；DevOverlay 顯示「若現在勝利」的預估總分與等第。

---

## 17. B、C 擁有、但 A 需要知道的介面

> 🆕3.0：B、C 新增與改變的類別見**第 29 節（C）**與**第 30 節（B、環境對話）**、故事步驟序列見**第 25 節**。本節舊內容和 3.0 衝突時以那幾節為準（例如 RulesIntroWindow 刪除、StoryEvent 改成步驟序列、故事一二不再有菸怪）。

### `SmokeMonster`（擁有者：B，B10、B12）
| 成員 | 說明 |
|---|---|
| 實作 `IHittable` | 不變 |
| `static IReadOnlyList<SmokeMonster> All`、`bool IsDefeated` | 不變（C 的小地圖） |
| ⚠️Obsolete `int PurificationUnits { get; set; }` | 🆕A24 不再使用：讀取回傳 `GameManager.GetMonsterUnits(Group)`，設定沒有作用 |
| 🆕A24 `MonsterGroup Group { get; set; }` | **類別**（Inspector 欄位 `group`，預設 `Tutorial` = 0 分）。生成器在 Instantiate 後設定；A 的 RefusalMonsterSpawner 設 `Refusal`（✅A24 已由 A 代改 B 的檔案，經 A 同意） |
| 🆕 `event Action<SmokeMonster> OnDefeated` / `static event Action<SmokeMonster> OnAnyDefeated` | 被擊敗 |
| ⚠️Obsolete `float ProgressValue` | 舊的百分比。🆕A24 標 Obsolete，B 確認沒人用後刪除 |
- 被擊敗：🆕A24 `GameManager.Instance.AddMonsterPurification(Group)`，並停止 SmokeSource。
- 🆕A15 B12 拒絕幫忙要配合的事（**暴露值、補生成、計時、恢復都在 A，B 不用寫計時**）：
  1. `TakeHit` 一開始若 `SmokeSource.IsIndestructible` 為 true → 播「打不動」回饋（例如彈開、灰色閃一下），**不算次數**、直接 return
  2. 監聽 `SmokeSource.OnRefusalStateChanged` 換「打不掉」外觀；出生時（**Awake／OnEnable**，不要在 Start）讀 `SmokeSource.RefusalActive` 決定初始外觀；OnDisable 取消監聽
  3. `AffectedByRefusal` 由 SmokeSource 自動設定（B 在 Awake 設 true 也可以，不衝突）
  4. 跟隨 NPC：監聽 `PhaseManager.OnRefusalNpcLine` 說台詞，講完呼叫 `NotifyRefusalNpcLineFinished()`
  5. GameScene：GameManager 物件加 `RefusalMonsterSpawner`、拖入 `SmokeMonster_Small.prefab`
  6. 煙霧半徑不擴大，**不用**做粒子縮放（`OnRadiusChanged` 留著，之後有需要再接）
- 行為：出生點半徑 3 公尺內遊走、每秒 1 公尺，不追擊、不攻擊。

### `SmokeMonsterSpawner`（擁有者：B，B10）
- 監聽 `PhaseManager.OnPhaseChanged`（Phase1 → 生成 5 隻）、`OnEventGapStarted`（每次 2 隻）；故事地點的 3 隻由 Director 生成。
- 🆕A24 生成時**只設定 `Group`**（第一階段 `Phase1`、空檔 `EventGap`、故事 `StoryEvent`），不再設定點數。
- 🆕3.0 空檔：自己記住這次空檔生成的 2 隻，全部打倒 → `PhaseManager.NotifyEventGapMonstersCleared()`（已實作）。

### `OpeningSequence`（擁有者：B，B7）
- 接受路線：隨機一位路人（老奶奶／小朋友／爸爸）→ 咳嗽 → 台詞（`DialogueUI`）→ 動手 → 暈倒 → `NotifyOpeningFinished()`。
- 拒絕路線：朋友點菸 → 車庫門開好 → `NotifyOpeningFinished()`。OnGUI 的「新手引導」文字移除，改由 TutorialManager 設任務提示。（**A11 已代改 OpeningSequence.cs 這兩處**，經 A 同意，B 請確認）

### 🆕 `StoryEventDirector` `Scripts/NPC/StoryEventDirector.cs`（擁有者：B，B9、B11、B12）
三個事件共用一套流程，差異放在 `StoryEventData`。
| 成員 | 說明 |
|---|---|
| `static StoryEventDirector Instance` | |
| `int ActiveEventIndex { get; }` | -1 = 沒有 |
| `event Action<int> OnEventStarted` | 傳送到故事地點時 |
| `event Action<int> OnEventCompleted` | |
| `event Action<int> OnHelpRefused` | |
- **監聽 `PhaseManager.OnStoryEventRequested(n)`** → NPC 跑來 → 求救對話 → （事件二、三）`HelpPromptUI` → 呼叫 `PhaseManager.ReportEventAccepted/ReportHelpRefused`。
- 拒絕後：求救 NPC 跟著玩家，實作 `IInteractable`（「按 E 和○○說話」），按 E 再跳一次「要幫忙嗎？」。
- 接下後：傳送 → 生成 3 隻事件菸怪（`MonsterGroup.StoryEvent`）→ 清完 → 故事對話 → 吸菸者 `IInteractable` 按 E → 結局 → `ItemRewards.Grant(道具)`＋交付對話 → 傳送回街道 → `PhaseManager.ReportEventCompleted(n)`。
- 每一步用 `TaskHint.SetTask("StoryEvent", data 裡的文字)` 更新任務提示；事件結束 `ClearTask("StoryEvent")`。

### 🆕 `StoryEventData` `Scripts/NPC/StoryEventData.cs`（ScriptableObject，擁有者：B；台詞內容由 C 的 DialogueData 提供）
| 欄位 | 說明 |
|---|---|
| `int EventIndex` | 0/1/2 |
| `bool CanRefuse` | 事件一 false |
| `string HelpQuestion` | 「要幫忙嗎？」視窗文字 |
| `DialogueData RequestDialogue, AfterClearDialogue, StoryDialogue, EndingDialogue, RewardDialogue` | C 做的台詞資料 |
| `bool GivesItem` / `ItemType RewardItem` | 事件一貼片、事件二口嚼錠；事件三給藏寶圖（不是道具，由 PhaseManager 處理） |
| `string FollowHint, ClearHint, InteractHint` | 任務提示文字 |

### 🆕 `StoryTeleporter` `Scripts/NPC/StoryTeleporter.cs`（擁有者：B）
- 淡出 → `PlayerController.TeleportTo(...)` → 淡入；期間 `GameManager.SetTimerPaused("Teleport", true)`、`SetControlLock("Teleport", true)`。

### BOSS 外觀、登場與結局（擁有者：B，B13、B15–B17）
- 🆕A14 **B 只改 `Prefabs/Boss/BossVisual.prefab`、`SmokeRingVisual.prefab`**（第 14 節 Prefab 結構）；B13 把 `Boss.prefab` 放進 GameScene、設定 `_groundPoint`。
- 監聽 `PhaseManager.OnBossIntroRequested` → 播登場（BOSS 衝上天、吸菸者從吸菸室散開）→ `PhaseManager.NotifyBossIntroFinished()`。重新挑戰會再播一次。🆕A27 **登場後直接開戰（沒有規則視窗）**；重新挑戰時玩家可以按左鍵跳過：監聽 `PhaseManager.OnBossIntroSkipped` → 立刻停止動畫、BOSS 與吸菸者放到結束位置、放開 `"Cutscene"` 鎖與鏡頭，**不用**再呼叫 `NotifyBossIntroFinished()`。
- 監聽 `BossController.OnStateChanged`、`OnSizeLevelChanged`（🆕A16 **B 縮放 BossVisual 成 `SizeScale`**）、`BossHealth.OnBossDamaged`（依 `DamageSource` 分近戰／噴霧）、`BossAttack.OnSmokeRingFired`、🆕A16 `OnSmokeZoneSpawned` → 播動畫、特效。菸炮已取消（A16 已刪除菸炮事件）。
- 🆕A16 B 也負責 `SmokeZoneVisual.prefab`（煙霧區外觀，半徑讀根物件 `BossSmokeZone.Radius`）。
- 監聽 `PhaseManager.OnEndingRequested` → BOSS 遺言（`DialogueUI`）→ 綠色城市 → `PhaseManager.NotifyEndingFinished()`。⚠️A14 **一監聽就一定要在播完時呼叫 `NotifyEndingFinished()`**，不然遊戲會停在結局、不會結算（沒有人監聽時 PhaseManager 會直接結算）。
- 過場鏡頭用 `PlayerController.SetCameraOverride`；期間 `SetTimerPaused("Cutscene", true)`、`SetControlLock("Cutscene", true)`。

### 🆕 `DialogueUI` `Scripts/UI/DialogueUI.cs`（擁有者：C，C8）
| 成員 | 說明 |
|---|---|
| `static DialogueUI Instance` | |
| `bool IsShowing { get; }` | |
| `void Show(IReadOnlyList<DialogueLine> lines, Action onFinished)` | B 呼叫；全部講完後呼叫 onFinished |
| `void Show(DialogueData data, Action onFinished)` | 同上，用資料檔 |
| `event Action OnDialogueStarted` / `event Action OnDialogueFinished` | |
- 顯示期間：`SetControlLock("Dialogue", true)`、`SetTimerPaused("Dialogue", true)`，結束放開。
- 翻下一句：**滑鼠左鍵或空白鍵**（C 自己讀；不要讀 E）。暫停中（`Time.timeScale = 0`）不能翻頁。

### 🆕 `DialogueData` `Scripts/UI/DialogueData.cs`（ScriptableObject，擁有者：C，C11）
- `List<DialogueLine> Lines`。開場路人、三個事件、道具交付（含真實用途與「實際用藥應經醫療專業人員評估」）、BOSS 遺言。

### 🆕 `HelpPromptUI`（擁有者：C，C9）— ✅ A21 已刪除（以下為舊紀錄）
- `static HelpPromptUI Instance`；`void Show(string question, Action onAccept, Action onRefuse)`；`bool IsShowing`。
- 顯示期間 `SetControlLock("HelpPrompt", true)`、`SetTimerPaused("HelpPrompt", true)`。
- 「按 E」提示：監聽 `PlayerInteractor.OnFocusChanged`，顯示 `InteractPrompt`（現在 HUD 已有，C9 可以搬過來或沿用）。

### 🆕 `RulesIntroWindow`（擁有者：C，C12）— ✅ A21 已刪除（以下為舊紀錄）
- （舊）監聽 `PhaseManager.OnRulesIntroRequested` → 顯示（道具用途、E 鍵捏熄與 QTE、如何攻擊 BOSS；不寫真實用途）→ 點擊 → `PhaseManager.NotifyRulesIntroClosed()`。
- 顯示期間 `SetControlLock("RulesIntro", true)`、`SetTimerPaused("RulesIntro", true)`。

### 🆕 `QteBarUI`（擁有者：C，C12）
- 監聽 `SmokerNPC.OnQteStarted` / 🆕A16 `OnQteProgress(NPC, 已按, 總共)` / `OnQteEnded(NPC, 成功)`；剩餘時間每幀讀 `SmokerNPC.ActiveQte` 的 `QteTimeRemaining / QteDuration`。

### 🆕 `BossHealthBar`（擁有者：C，C12）
- 監聽 `PhaseManager.OnBossFightStarted` 顯示、`BossHealth.OnBossDefeated` 隱藏；`BossHealth.OnBossHpChanged(目前, 最大)` 更新。
- 收到 `GameManager.OnPhase3Retry` 隱藏（下一次 OnBossFightStarted 再顯示）。

### `HUD`（擁有者：C，C10）
- 用時：每幀讀 `GameManager.Instance.ElapsedTime`（不要再讀 `RemainingTime`）。
- 淨化：`OnProgressChanged`／`PurificationProgress`（不變）。
- 任務提示：`TaskHint.OnTaskChanged`、`TaskHint.CurrentTask`；短暫提示：`TaskHint.OnToast`。

### `Inventory` / `InventoryUI` / `HealthItemData`（擁有者：C，C7）
- `Inventory`：`static Instance`、`int GetCount(ItemType)`、`ItemType? SelectedItem`、`event Action OnInventoryChanged`。
- 監聽 `ItemRewards.OnItemGranted` 加道具。
- 滾輪切換、右鍵使用（C 讀；**兩個都要**先檢查 `PlayerController.IsActionAllowed(PlayerAction.UseItem)`，新手教學期間會被鎖）→ `PlayerEffects.TryUseItem(type)` → 回傳 `Consumed` 才減 1（結果表見第 12 節）。
- 噴霧冷卻：`SprayCooldownRemaining ÷ SprayCooldown`；「此道具將於第三階段使用」A 已自動顯示 Toast（A26），背包不用再顯示（要做音效可聽 `OnItemUseRejected`）。
- 背包只放 3 種道具（`ItemType` A13 起只剩這 3 個）；藏寶圖不放進背包。
- 重新挑戰（**A11 改**）：背包快照改由 A 的 `Phase3Checkpoint` 保存，**C 不用自己記**。C 提供 `GetCount(ItemType)` 與 ✅`SetCount(ItemType, int)`（C 已完成）；✅A19 **由 A 的 GameManager 呼叫 `SetCount` 還原**，C 不用監聽 `OnPhase3Retry` 還原背包。見第 22 節。
- `HealthItemData` 欄位至少：`ItemType Type`、`string DisplayName`、`Sprite Icon`、`string InfoText`。

### `MiniMap`（擁有者：C，C13）
- 菸怪 `SmokeMonster.All`；吸菸室：Inspector 拖場景物件；寶箱 `TreasureChest.Instance`（`IsRevealed` 才顯示，或監聽 `PhaseManager.OnTreasureMapObtained`）；第三階段 `SmokerNPC.All`（🆕A16 **只顯示 `IsVisible` 的**；`IsSmoking` false 熄滅）。不顯示求救 NPC。

### `ResultUI`、暫停選單（擁有者：C，C14）
- `OnGameEnded`：`ScoreResult.CanRetryFromPhase3` 為 true 才顯示「從第三階段重新挑戰」→ `GameManager.RetryFromPhase3()`；收到 `OnPhase3Retry` 隱藏。
- 「重新開始」→ `GameManager.RestartToOpening()`；「返回主選單」→ `GameManager.ReturnToMainMenu()`；「繼續遊戲」→ `GameManager.SetPaused(false)`。

---

## 18. 三條關鍵流程（誰呼叫誰）

> 🆕3.0：序章、故事、寶箱 → BOSS 的新流程見**第 31 節**。本節 a、b 已過時（40 秒空檔、規則視窗、故事一二的菸怪），只留作參考；c 的「打倒 → 結局 → 結算」仍有效。

`→ 呼叫方法`　`⇒ 發出事件（誰在聽）`

### a. 新手教學 → 第一階段 → 事件一 → 40 秒 → 事件二（含拒絕再接受）→ 事件三
```
[B] OpeningSequence：拒絕 → 朋友點菸 → 車庫門開好
    → RouteManager.NotifyOpeningFinished()
        ⇒ OnOpeningFinished(RefuseSmoke)                         （PhaseManager 聽）
[A] PhaseManager：Phase = Tutorial ⇒ OnPhaseChanged(Tutorial)
    → GameManager 進入 Playing（HP、用時開始跑）⇒ OnRoundStarted
    → TutorialManager.BeginTutorial()
[A] TutorialManager：4 步驟（鎖操作、TaskHint.SetTask("Tutorial", …)）⇒ OnStepChanged（B 發光）
    教學菸怪被打倒 ⇒ OnTutorialFinished → PhaseManager.NotifyTutorialFinished()
[A] PhaseManager：Phase = Phase1 ⇒ OnPhaseChanged(Phase1)（B 生成 5 隻）
    → GameManager：用時歸零、HP 補滿、暴露值與淨化歸零 ⇒ OnRunReset
    TaskHint「消滅所有的煙怪吧！」
[B] 菸怪被打倒 → GameManager.AddPurification(40) ×5 ⇒ OnProgressChanged
[A] PhaseManager：淨化 ≥ 200（整數判斷）⇒ OnPurificationMilestone(20) → Phase = Phase2 ⇒ OnPhaseChanged(Phase2)
    TaskHint「城市中還有很多需要幫助的人，快去看看吧！」
    ⇒ OnStoryEventRequested(0)                                   （B Director 聽）
[B] Director：小男孩跑來 → DialogueUI.Show(求救) → 強制 → PhaseManager.ReportEventAccepted(0)
    → StoryTeleporter 淡出傳送 → 生成 3 隻（33/33/34）→ 清完 → 故事對話
    → 爸爸 IInteractable（按 E 捏熄菸蒂）→ 結局 → ItemRewards.Grant(NicotinePatch) ⇒ OnItemGranted（C 背包）
    → 交付對話（真實用途）→ 傳送回街道 → PhaseManager.ReportEventCompleted(0)
[A] PhaseManager ⇒ OnEventGapStarted(0)（B 生成 2 隻）… 40 秒（暫停計時時也停）
    ⇒ OnEventGapEnded(0) ⇒ OnStoryEventRequested(1)
[B] Director：女孩跑來 → 求救對話 → HelpPromptUI.Show
    └ 拒絕 → PhaseManager.ReportHelpRefused(1)
        [A] SmokeSource.SetRefusalState(true) ⇒ SmokeSource.OnRefusalStateChanged(true)（B：打不掉的外觀）
            ⇒ OnHelpRefusedChanged(true)（B：女孩跟著玩家）
            ⇒ OnRefusalNpcLine(1, 台詞)（B：女孩說話 → NotifyRefusalNpcLineFinished()）→ Toast 警告
            暴露值全場每秒 +2；RefusalMonsterSpawner 每 3 秒在玩家附近淡入 1 隻菸怪（最多 15）
        [B] 玩家對女孩按 E → 再跳 HelpPromptUI（再拒絕 → ReportHelpRefused(1) → 台詞與警告再一次）
    └ 幫忙 → PhaseManager.ReportEventAccepted(1)
        [A] SmokeSource.SetRefusalState(false) ⇒ OnHelpRefusedChanged(false)；補生成的菸怪淡出刪除；暴露值恢復一般規則
        [B] 傳送 → …（同事件一）→ Grant(NicotineGum) → ReportEventCompleted(1)
[A] ⇒ OnEventGapStarted(1) … 40 秒 ⇒ OnStoryEventRequested(2)
[B] 老奶奶事件（流程同事件二）→ ReportEventCompleted(2)
```

### b. 藏寶圖 → 寶箱 → BOSS 登場 → 規則視窗 → BOSS 戰
> ⚠️ 這是 2.x 的流程，**3.0 以第 31 節 c 為準**（A27：沒有規則視窗、道具取得畫面關掉才進第三階段、重新挑戰可跳過登場）。
```
[A] PhaseManager：ReportEventCompleted(2) → HasTreasureMap = true
    ⇒ OnTreasureMapObtained（C 小地圖顯示寶箱）；TaskHint「到吸菸室裡看看吧！」
    → TreasureChest 顯示模型與碰撞體 ⇒ OnChestRevealed（B 出現特效）
[A] 玩家對 TreasureChest 按 E
    └ 淨化 < 600 → TaskHint.ShowToast("路上好像還有還沒消除的煙怪") ⇒ OnChestLocked
    └ 淨化 ≥ 600 → ⇒ OnChestOpened（B 開箱特效）→ ItemRewards.Grant(NicotineSpray)
                → PhaseManager.EnterPhase3()
[A] PhaseManager：教學與三個事件視為完成 → GameManager.LockPurificationForPhase3()（淨化 600，整場 BOSS 戰固定）
    ⇒ OnPurificationMilestone(60)（若還沒達到）
    → Phase3Checkpoint.SaveFirstEntry(快照)（只有第一次進入時存；第 22 節）
    → Phase = Phase3 ⇒ OnPhaseChanged(Phase3)
    → BossController.BeginIntro() ⇒ OnStateChanged(Intro)（不攻擊、不受傷、不冒煙）
    ⇒ OnBossIntroRequested                                        （B 聽）
[B] 登場演出（SetTimerPaused/SetControlLock "Cutscene"、SetCameraOverride）
    → PhaseManager.NotifyBossIntroFinished()
[A] PhaseManager ⇒ OnRulesIntroRequested                          （C 聽）
[C] RulesIntroWindow 顯示 → 玩家點擊 → PhaseManager.NotifyRulesIntroClosed()
[A] PhaseManager ⇒ OnBossFightStarted（C 血條顯示）
    → BossController.StartFight() ⇒ OnStateChanged(Ground)（A14；A16 改成先 Sky）；開始冒煙；（A16）SmokerNPC 全部開始抽菸
```

### c. BOSS 戰 → 最終局面 → 打倒 → 結局 → 結算（含重新挑戰）
```
[A] BossController：Sky 12 秒 ⇄ Ground 8 秒 ⇒ OnStateChanged（B 起飛、降落）
    Ground、Sky：每 2 秒菸圈 ⇒ OnSmokeRingFired（菸炮已取消）；天上的菸圈落地 ⇒ BossSmokeZone 3 秒 ⇒ OnSmokeZoneSpawned
    命中玩家 → PlayerHealth.TakeDamage(8, SmokeRing) ⇒ OnDamaged
    BossHealth 每秒回血（依 SmokerNPC.SmokingCount）⇒ OnBossHpChanged（C 血條；淨化進度不變，停在 60%）
    血量跨過 75／50／25% ⇒ OnSizeLevelChanged（變低、變小；回血會升回去）⇒ B 縮放 BossVisual
[玩家] 近戰（地面）→ BossHealth.TakeHit ⇒ OnBossDamaged
       噴霧 → PlayerEffects.TryUseItem(Spray) ⇒ OnSprayFired（B 特效）→ BossHealth.TakeDamage(7.5, Spray)
       對 SmokerNPC 按 E → QTE ⇒ SmokerNPC.OnQteStarted（C 進度條）
         成功 ⇒ OnQteEnded(true) ⇒ OnAnySnuffed ⇒ OnSmokingCountChanged
[A] 捏熄最後一位（SmokingCount = 0）→ BossController 立刻降落 ⇒ OnStateChanged(Final)
    不回血、不吐菸圈（7 公尺煙霧停掉，3.0-D56）；降落後玩家 3 公尺內 ⇒ OnMeleeWindup ⇒ 0.6 秒 ⇒ OnMeleeSwing（每 3 秒最多一次）
    TaskHint「打倒大煙怪！」
[A] BossHealth 歸零 ⇒ OnBossDefeated（C 血條隱藏）
    → BossController：停止攻擊、清掉場上菸圈、停止冒煙 ⇒ OnStateChanged(Defeated)
    → GameManager.NotifyBossDefeated()：淨化 = 1000、停止用時（暫停計時 key "BossDefeated"）、記下 HP
    PhaseManager ⇒ OnPurificationMilestone(100) → Phase = Ending ⇒ OnPhaseChanged(Ending) ⇒ OnEndingRequested（B 聽）
[B] 結局演出（BOSS 遺言、綠色城市）→ PhaseManager.NotifyEndingFinished()
    （沒有人監聽 OnEndingRequested 時，PhaseManager 直接進下一行）
[A] → GameManager.FinishWithVictory() ⇒ OnGameEnded(result)（C 結算畫面）

失敗：教學以外的任何時候 HP 歸零 ⇒ PlayerHealth.OnDied → GameManager 結算 ⇒ OnGameEnded
    （教學中 HP 歸零 → TutorialManager 補滿重來 ⇒ OnTutorialRestarted，不結算）
    第三階段失敗 → result.CanRetryFromPhase3 = true
[C] 按「從第三階段重新挑戰」→ GameManager.RetryFromPhase3()
[A]（✅A19）記下用時 → 重新載入 GameScene → 等一幀 → 直接從第三階段起點開始（第 22 節）
    HP、背包還原成第一次的快照、用時接續 ⇒ OnPhase3Retry ⇒ OnBossIntroRequested（重播登場，🆕A27 可按左鍵跳過）⇒ OnBossFightStarted（3.0 沒有規則視窗）
```

---

## 19. 任務提示文字的來源（`TaskHint`）

> 🆕3.0：故事中的提示改由 B 的步驟資料設定（`TaskHint.SetTask("StoryEvent", …)`，例如「附近似乎有人需要幫助。按下 E 與 ○○ 對話。」「○○ 似乎有東西想交給你。」）；「第三階段才能使用」改成「此道具將於第三階段使用」（A26）。

| 時機 | 誰設 | source | 文字 |
|---|---|---|---|
| 教學 4 步驟 | A TutorialManager | `Tutorial` | 見第 5 節 |
| 第一階段 | A PhaseManager | `Phase` | 消滅所有的煙怪吧！ |
| 第一 → 第二階段 | A PhaseManager | `Phase` | 城市中還有很多需要幫助的人，快去看看吧！ |
| 事件中各步驟 | B Director | `StoryEvent` | `StoryEventData` 的 FollowHint／ClearHint／InteractHint |
| 拒絕幫忙中 | — | — | 🆕A15 **刪除**（沒有任務提示） |
| 拒絕的警告（NPC 講完台詞後） | A PhaseManager | Toast | 因為無情地拒絕幫忙，城市煙霧瀰漫……再這樣下去會有生命危險！ |
| 拿到藏寶圖 | A PhaseManager | `Phase` | 到吸菸室裡看看吧！ |
| BOSS 戰 | A BossController | `Boss` | 捏熄吸菸者的菸，打倒大煙怪！／（Final）打倒大煙怪！ |
| 短暫提示 | A PlayerEffects／TreasureChest | Toast | 此道具將於第三階段使用／路上好像還有還沒消除的煙怪 |

---

## 20. 舊介面處理表

### 🆕3.0（第三次檢核）

| 舊介面 | 處理 | 誰、哪個任務 |
|---|---|---|
| A15「拒絕時煙霧範圍擴大」 | 早就沒有做（A15 改成全城 +2＋補生成）。`PhaseManager.RefusalSmokeMultiplier`（固定 1）、🆕A25 `SmokeSource.RefusalMultiplier`、`SmokeSource.SetRefusalState(bool, float)` **⚠️Obsolete**（改用 `SetRefusalState(bool)`）；`SmokeSource` 的 key 倍率、`OnRadiusChanged` **保留**（之後可能用） | A22、A25 標記；I7 刪除 |
| 空檔 40 秒 | ✅A24 改 20 秒＋清完提前。欄位改名 `_storyGapSeconds`，場景舊值自動忽略，**不用改場景**（C 的 C10HUDTest、C13MiniMapTest 裡的欄位名稱字串已由 A 代改）| A24 |
| `PhaseManager.OnRulesIntroRequested`、`NotifyRulesIntroClosed()` | **已刪除** | ✅ A21 刪除（RulesIntroWindow、C13MiniMapTest 同時刪除）|
| `RulesIntroWindow`（C） | 刪除 | ✅ A21（A 代做，選單 `Tools/Smokee/A21 - 清理舊 UI`）|
| `BossState.Intro` 的說明「登場動畫＋規則視窗」 | 改成「登場動畫」，列舉值不變 | A22 |
| 舊的開場選擇 `C2OpeningDialog`（C） | 改用 ChoiceUI | ✅ A21 刪除（PrologueSequence 備援一起拿掉）|
| `HelpPromptUI`（C） | 故事改用 ChoiceUI 後不用 | ✅ A21 刪除 |
| StoryEvent 舊流程（`StoryEventDirector` 的硬寫流程、`SimpleStoryNPC`、`StoryLocationController`、故事編號 1–3、舊 `Input.GetKeyDown`）| 改成步驟序列（第 25 節） | B20（B 的檔案，A 不標記）|
| 故事一、二的菸怪；`GetMonsterUnits(StoryEvent)` 33／33／34 | StoryEvent 淨化改 0（✅A24）；配置移除 | B20（配置）|
| `PhaseManager._storyEventMonsterUnits`（陣列）與其他菸怪淨化欄位 | ✅A24 搬到 GameManager（`_storyMonsterUnits` 等，單一值），PhaseManager 的舊值會被忽略 | — |
| `PhaseManager.GetMonsterUnits(group, index)` | ⚠️Obsolete（A24），轉呼叫 `GameManager.GetMonsterUnits(group)` | A 在 I5 刪除 |
| `SmokeMonster.PurificationUnits`、`ProgressValue`（B） | ⚠️Obsolete（A24，經 A 同意代改），改用 `Group` | B 確認後刪除（I7） |
| 「首次必出不重播」（GDD 11.3） | 取消，全部重播（DECISIONS 3.0-D12） | — |
| NpcFollowGuide、故事二跟隨步行 | 不做（DECISIONS 3.0-R3） | — |
| QTE 5 次 | 8 次（程式預設已是 8；4 個 Prefab 的 Inspector 值要確認）| A20 確認 |
| `PlayerAttack.OnHit(IHittable, Vector3)` | 保留（新程式用 `OnHitResolved`）| — |
| `SetTimerPaused` 等 | 保留、不 Obsolete（DECISIONS 3.0-D8）| — |
| `TaskHint` 的「第三階段才能使用」 | 文字改「此道具將於第三階段使用」 | ✅A26 |
| B `BossVisualFeedback` 的階段 Toast | 改由 BossHintDirector | ✅ A21 已刪除（A 代改，照企劃書 8.3 不留「飛到空中」）|
| 開發者鍵 1／2／3 | 改 Shift + 1／2／3 | A26 |
| 第二次檢核留下的 ⚠️Obsolete（`RemainingTime`、`AddPurificationProgress`、`NotifyPlayerLeftAlley`、`AlleyExitTrigger`、`MonsterSize.Large`） | 先確認沒有人用，再刪 | ✅I5 已檢查：`MonsterSize.Large` 已刪；其他沒有人用（`NotifyPlayerLeftAlley` 只剩 A 的 `AlleyExitTrigger`，GameScene 沒掛），I7 刪 |

### 2.x（第二次檢核）

| 舊介面 | 處理 | 誰、哪個任務 |
|---|---|---|
| `GameManager.RoundDuration`、`OnFinalMinute`、`StartRound()`、`DevSetRemainingTime()` | ✅ A11 已刪除 | — |
| `GameManager.RemainingTime` | ⚠️Obsolete（C 的 `HUD.cs` 還在用；A11 起暫時回傳用時） | C10 改讀 `ElapsedTime` 後，A 在 I3 刪除 |
| `GameManager.AddPurificationProgress(float)` | ⚠️Obsolete，暫時轉呼叫 | B10 改用 `AddPurification(int)` 後，A 在 I3 刪除 |
| `ScoreCalculator.Calculate`（6 個參數）、`ScoreResult.RemainingSeconds` | ✅ A11 已刪除 | — |
| `RouteManager.NotifyPlayerLeftAlley()`、`AlleyExitTrigger` | ⚠️Obsolete（A11 起不做任何事；GameScene 還掛著元件） | B 從 GameScene 移除元件；A 在 I3 刪檔 |
| `GameManager` Inspector `autoStartRound` | ✅ A11 改成 `devAutoStart`（Off／Tutorial／Phase1） | — |
| `MonsterSize.Large` | ✅I5 已刪除 | — |
| `ItemType.NicotineInhaler`、`Champix`、`Bupropion` | ✅A13 已刪除（沒有人在用；其他道具編號不變） | — |
| `PlayerAttack.HitCount` | ✅A13 已刪除 | — |
| `ExposureSystem.RiseMultiplier`、`IsVisualSuppressed` | ✅A13 已刪除（`VisualExposure` 保留，永遠等於 `Exposure`） | — |
| `PlayerEffects.ApplyItem`、`OnEffectStarted`、`OnEffectEnded` | ✅A13 已刪除 | — |
| `BossAttack.OnSmokeCleared` | ✅A13 已刪除，改用 `ClearableSmoke.OnCleared` | — |
| 菸炮（`BossAttack.OnCannonFired`、`OnCannonLanded`、Inspector 菸炮欄位、`BossCannonShell`） | ✅A16 已刪除，改成 `OnSmokeZoneSpawned`（`DamageSource.SmokeCannon` 列舉值保留不用） | — |
| DevTools `FakeBoss` | A14 改用真的 BOSS；A14 選單已從 TestScene_A 移除物件 | A 在 Unity Project 視窗刪除 `FakeBoss.cs` |
| `PlayerController.SetControlEnabled` | 保留（等於 key "Default"） | — |
| `SmokeMonster.ProgressValue` | B 的檔案，A 不標記 | B10 改成 `PurificationUnits` |
| `EscortNPC`、`SafeZone`、`GuideLine` | 刪除 | B7（在 Unity Project 視窗） |
| `Assets/_Project/UI/InGameMenu.cs` | 刪除（暫停選單改由 C 做） | B7（在 Unity Project 視窗） |
| `ChestController`、`QuizManager`、`QuizData` | 刪除 | C7（在 Unity Project 視窗） |
| `OpeningSequence` 的 OnGUI「新手引導」文字 | 移除，改用 TaskHint | B7 |
| `DevOverlay`、`DevHotkeys` 的倒數功能 | ✅ A11 改成用時與模擬按鍵；一開場跳到第三階段在 F4 | F4 |
| `Editor/ScoreCheckTools.cs` | ✅ A11 改用用時 | — |
| 第三階段淨化 = 60% + 40% ×（1 − BOSS 血量比例） | ✅ A11 取消（不連動，見第 3 節） | — |

---

## 21. 數值清單（全部做成 Inspector 參數）

> 🆕3.0 新增或改變的數值見**第 32 節**；兩邊不同時以第 32 節為準。

| 數值 | 預設 | 放在 |
|---|---|---|
| HP 最大值 | 100 | PlayerHealth |
| 暴露值 100 每秒扣血 | 5 | PlayerHealth |
| 範圍內上升係數／範圍外下降 | 10／3 | ExposureSystem（Player.prefab 已存 10／3） |
| 警示門檻／100 時移速倍率 | 80／0.7 | ExposureSystem |
| 煙霧半徑：小菸怪、吸菸 NPC／BOSS／煙霧區 | 4／7／3【暫定】 | SmokeSource（各 Prefab；煙霧區的半徑由 BossAttack 設定） |
| 菸怪淨化值：教學／第一階段／空檔／事件 | 🆕A24 0／40 ×5／25 ×4／0（＋故事完成 100 ×3） | 🆕A24 **GameManager**（`GetMonsterUnits`）；PhaseManager 開始時檢查總和 = 600 |
| 第一階段目標／寶箱門檻 | 200／600 | PhaseManager、TreasureChest |
| 事件間隔 | 🆕A24 20 秒（清完提前） | PhaseManager `_storyGapSeconds` |
| 拒絕：暴露值全場每秒上升 | 2 | ExposureSystem（`_refusalRiseRate`） |
| 拒絕：補生成間隔／上限／距離／淡入／淡出 | 3 秒／15 隻／2–10 公尺／0.8／0.8 秒 | RefusalMonsterSpawner |
| 拒絕：NPC 台詞／警告文字／警告秒數／沒人接台詞時台詞顯示秒數 | 見第 4 節／4／3 | PhaseManager |
| 教學：走到目標判定半徑／靠近菸怪半徑／沒有目標時要走的距離 | 1.5／3／3【暫定】 | TutorialManager |
| 菸怪：受擊次數／遊走半徑／速度 | 3／3／1 | SmokeMonster（B） |
| 近戰：距離／角度／冷卻 | 2／90／0.5 | PlayerAttack |
| 貼片回血 | 30 | PlayerEffects |
| 口嚼錠半徑 | 15 | PlayerEffects |
| 噴霧傷害／冷卻／最遠距離 | 7.5／1.5／50【暫定，A16-1 從 30 改】 | PlayerEffects |
| BOSS 最大血量／近戰受傷 | 150／3 | BossHealth（噴霧 7.5 在 PlayerEffects） |
| 回血：地面每人／天上基本／天上每人 | 1／1／1 | BossHealth |
| 地面停留／天上停留 | 8／12 | BossController |
| 天上高度（4 級）／體型（4 級）／起飛降落秒數 | 12、10、8、6 公尺【暫定】／1、0.85、0.7、0.55【暫定】／1.5【暫定】 | BossController |
| 菸圈（地面、天上共用）：間隔／傷害／速度／存在時間／命中半徑／瞄準高度 | 2／8／6／10（A16-1 從 4 改）／0.8／1【後四個暫定】 | BossAttack |
| 天上菸圈落地的煙霧區：時間／半徑 | 3／3【半徑暫定】 | BossAttack |
| 物理攻擊：距離（水平）／間隔／傷害／預備時間 | 3／3／10／0.6【暫定】 | BossAttack |
| QTE：距離／角度／次數／時間 | 2／90／5／2 | SmokerNPC |
| 用時分：滿分時間／每 30 秒扣 10（依秒數比例、四捨五入到整數） | 480／30／10 | 🆕A18 `ScoreSettings`（GameManager 的 `scoreSettings`；留空用預設值） |
| 評分權重 | 0.6／0.4 | 🆕A18 `ScoreSettings` |
| 等第門檻 S／A／B／C、頭銜文字 | 90／80／70／60、企劃書 11.5 | 🆕A18 `ScoreSettings` |

---

## 22. 🆕A11 第三階段起點 `Scripts/Core/Phase3Checkpoint.cs`（擁有者：A；A11 快照存取，✅A19 還原與重新載入，✅A19／F4 開發者一開場就跳）

> 🆕3.0：重新挑戰時**所有動態提示都重播**，提示紀錄不存進快照（DECISIONS 3.0-D12）。✅A19：`Inventory.SetCount` C 已完成，由 A 呼叫。

「從第三階段重新挑戰」（A19）和「開發者跳到第三階段」（F4）共用**同一個**起點流程與**同一份**快照。

### 規則（GDD 11.3、DECISIONS）
| 項目 | 重新挑戰時 |
|---|---|
| 誰可以重新挑戰 | 只有**第三階段失敗**（`CanRetryFromPhase3`）；其他時候 `RetryFromPhase3()` 只印 Log、什麼都不做。**次數不限**（DECISIONS 3.0-D41） |
| HP、道具 | 還原成「**第一次**」進入第三階段時的快照（寶箱的噴霧進背包之後才存）；之後再重試也一樣用第一次的 |
| 用時 | **持續累計**，接著失敗那一刻繼續算（失敗那一場的時間也算）；載入場景、登場動畫期間不算 |
| 結算的血量分 | 打倒 BOSS 那一刻的 HP（打倒後這一局就結束，所以就是「最後一次打倒 BOSS 時的 HP」） |
| 淨化進度 | 從 60% 開始；新手教學與三個事件都視為已完成 |
| BOSS 登場 | 重播，可按左鍵跳過（3.0-D17）；開發者一開場就跳視為第一次進入，不能跳過 |
| 動態提示 | 全部重播（3.0-D12） |
| 重新挑戰次數 | 結算畫面**不顯示**，只在 DevOverlay 顯示（3.0-D41） |
| 二手菸暴露秒數（`SmokeSeconds`） | **不累計**，每次重新載入歸零（3.0 結算畫面沒有這一項、也不計分；3.0-D41） |
| 開發者一開場就跳到第三階段（開場中按 Shift+2） | 沒有快照時用**預設快照**：HP 100，貼片 1、口嚼錠 1、噴霧 1；用時從 0 開始；不算重新挑戰次數 |
| 開發者在第一、二階段中跳過去（Shift+2） | 🆕A30 **改成重新載入**（3.0-D51）：已經有快照就用快照；沒有時用當下真實的 HP 與道具（沒有噴霧先補一個）存成快照。用時接續、不算重新挑戰次數、登場不能跳過 |
| 🆕A30 開發者跳到故事前、寶箱前（Shift+7／8／9／0） | 重新載入；**清掉舊快照**（等於新的一局）；狀態見下方 (f) |

### (a) 快照資料
```csharp
[Serializable] public struct ItemStack { public ItemType Type; public int Count; }

[Serializable] public class Phase3Snapshot {
    public float Hp;                 // 第一次進入第三階段時的 HP
    public List<ItemStack> Items;    // 背包內容（三種都記，0 個也記）
    public bool  ItemsCaptured;      // 道具有沒有真的記下來（場景沒有背包時是 false，還原時不要動背包）
    public float ElapsedAtEntry;     // 第一次進入時的用時（參考用）
    public bool  IsDefault;          // 開發者預設快照
}
```

### (b) 放在哪裡、什麼時候清除
```csharp
public static class Phase3Checkpoint {
    public static bool HasSnapshot { get; }
    public static Phase3Snapshot Snapshot { get; }        // 回傳複製品；沒有時 null
    public static bool  IsRetryPending { get; }           // 🆕A30 意思放寬：下一次載入 GameScene 要「跳過序章與開場」，由 A 直接套用起點（重新挑戰或開發者跳關；B 的開場、序章看這個跳過，B 不用改）
    public static DevJumpTarget PendingDevJump { get; }   // 🆕A30 開發者跳關的目的地（None／Story1／Story2／Story3／TreasureChest／Phase3）
    public static bool  IsPendingDevStart { get; }        // ✅A19 待處理的是「開發者一開場就跳」（不是真正的重新挑戰）
    public static float CarriedElapsedTime { get; }       // 重新挑戰要接續的用時
    public static int   RetryCount { get; }               // 重新挑戰次數
    public static bool  SaveFirstEntry(Phase3Snapshot s); // 【只給 PhaseManager】已經有快照就不覆蓋，回傳 false
    public static Phase3Snapshot CreateDefault();         // 預設快照
    public static bool  RequestRetry(float elapsed);      // ✅A19【只給 GameManager】沒有快照回傳 false；次數 +1
    public static void  RequestDevStart();                // ✅A19【只給 GameManager 的開發者跳關】沒有快照就存預設快照
    public static void  RequestDevStart(float carried, Phase3Snapshot fallback); // 🆕A30 沒有快照時存 fallback（null = 預設快照）
    public static bool  RequestDevJump(DevJumpTarget t, float carried);          // 🆕A30 故事前／寶箱前；清掉舊快照與重新挑戰次數
    public static void  ConsumePendingRetry();            // ✅A19【只給 PhaseManager】套用起點時取消待處理標記
    public static void  Clear();
}
```
- static 類別，**重新載入場景後資料還在**（不像 TaskHint 會在載入場景時清空）。
- 清除時機：`GameManager.RestartToOpening()`、`ReturnToMainMenu()`、每次按 Play。動態提示紀錄不在這裡，重新載入場景就清空。
- 存快照的時機：`PhaseManager` 進入第三階段時（寶箱 `EnterPhase3`、開發者 Shift+2）。
- 🆕A17 寶箱先 `Grant(NicotineSpray)` 才呼叫 `EnterPhase3`；開發者 Shift+2 跳過寶箱時，背包沒有噴霧會先補一個。

### (c) 起點流程：重新載入 GameScene（✅A19）
1. C 的結算畫面按「從第三階段重新挑戰」→ `GameManager.RetryFromPhase3()`（開發者：結算後按 **R**）
2. `Phase3Checkpoint.RequestRetry(目前用時)` → 重新載入 GameScene（開發者一開場就跳：`DevStartFromPhase3()` → `RequestDevStart()` → 重新載入）
3. 場景載入後：B 的序章、開場看到 `IsRetryPending` 不播放；GameManager 不跑開發者自動開始；PhaseManager **等一個 frame**（讓所有物件的 Start 都跑完、監聽都接好）
4. PhaseManager：`ConsumePendingRetry()` → `TutorialManager.HideTutorialMonsterForPhase3Start()`（車庫裡的教學菸怪收起來）
5. `GameManager.BeginFromPhase3Checkpoint(快照, 接續用時)`：進入 Playing、用時 = 接續用時、`PlayerHealth.ResetHp(快照 HP)`、`ExposureSystem.ResetExposure()`、`Inventory.SetCount` ×3、開啟玩家操作（RouteManager 開場時關掉的）、玩家移到 `Phase3StartPoint`（沒有就留在出生點）
6. ⇒ `GameManager.OnPhase3Retry`（**意思：已經從第三階段起點開始了**）
7. → PhaseManager `StartPhase3(isRetry: 重新挑戰 true／開發者跳關 false)` → 淨化 600 鎖住 → 吸菸 NPC 出現 → `Phase = Phase3` ⇒ `OnBossIntroRequested`（重播登場；重新挑戰時右下角「按左鍵跳過」）→ 播完或跳過 ⇒ `OnBossFightStarted`（快捷欄滑入）→ BOSS 戰

選重新載入的原因：場景內要重設的東西太多（BOSS、吸菸 NPC、菸圈、煙霧區、QTE、道具冷卻、提示紀錄、故事 NPC、菸怪、寶箱、特效、UI），容易漏；重新載入後每個物件都是全新的。B、C 的 UI 與場景物件**不用寫重設方法**。

### (d) 🆕A19 `Phase3StartPoint`（`Scripts/Core/Phase3StartPoint.cs`，擁有者：A）
- 只有位置與方向，沒有邏輯（Scene 視窗畫橘色圓圈與箭頭）。重新挑戰、開發者一開場就跳時，玩家放到這裡。
- **B 在 GameScene 放一個空物件掛上它**，建議放在吸菸室旁的寶箱附近（和正常打開寶箱時玩家所在的位置差不多）；場景裡只放一個。

### (f) 🆕A30 開發者跳關的狀態（DECISIONS 3.0-D51）
| 跳到哪裡（按鍵） | 階段 | 淨化 | 已完成的故事 | 背包 | HP／暴露值 | 玩家位置 |
|---|---|---|---|---|---|---|
| 故事一開始前（Shift+7） | 第二階段，故事一等待接受 | 200 | 無 | 無 | 滿／0 | B 的 `StoryEventDirector.streetReturnPoint`（沒有就 `Phase3StartPoint`） |
| 故事二開始前（Shift+8） | 第二階段，故事二等待接受 | 350 | 一 | 貼片 1 | 滿／0 | 同上 |
| 故事三開始前（Shift+9） | 第二階段，故事三等待接受 | 500 | 一、二 | 貼片 1、口嚼錠 1 | 滿／0 | 同上 |
| 寶箱前（Shift+0） | 第二階段，有藏寶圖 | 600 | 全部 | 貼片 1、口嚼錠 1 | 滿／0 | 寶箱正前方（藍色 Z 軸）3 公尺、面向寶箱（PhaseManager `_devChestStandDistance`） |
| 第三階段（Shift+2） | 第三階段 | 600 鎖住 | 全部 | 快照 | 快照 HP／0 | `Phase3StartPoint` |

- 淨化 = 第一階段 200 + 每段完成的故事 100 + 已過的空檔（每段 2 隻 × 25，視為都打掉）。不觸發淨化飄字；空檔菸怪不會出現在街上。
- 序章、開場選擇、新手教學、第一階段都跳過；序章視為看過（之後「重新開始」直接回到開場選擇）。
- 流程：`RequestDevJump` → 重新載入 → PhaseManager 等一幀 → `ConsumePendingRetry()` → 藏教學菸怪 → `GameManager.BeginFromDevJump` → 切到第二階段 → 對已完成的故事觸發 `OnStoryStateChanged(Completed)` → `RequestStoryEvent(n)`（寶箱前：`OnTreasureMapObtained`）。

### (e) B、C 配合狀況
| 誰 | 內容 | 狀態 |
|---|---|---|
| C `Inventory` | `GetCount`、`SetCount` | ✅ 已完成；A 呼叫 |
| C `ResultUI`（C14） | `CanRetryFromPhase3` 為 true 顯示按鈕 → `RetryFromPhase3()` | C14 合併時接上 |
| C 快捷欄、BOSS 血條、提示 UI | 收到 `OnPhase3Retry` 隱藏／清空 | ✅ 已有（重新載入後本來就是新的） |
| B `PrologueSequence`、`OpeningSequence` | `IsRetryPending` 為 true：不播序章與開場、車庫門直接開、朋友不點菸 | ✅ B 已完成 |
| B GameScene | 放一個 `Phase3StartPoint` | 【待 B】 |
| B 故事 NPC、菸怪生成 | 重新挑戰時不會收到第一、二階段的事件，不會出現（A 看程式是這樣）| 【請 B 在 GameScene 實測確認】 |
| B16 BOSS 登場 | 監聽 `OnBossIntroSkipped` 立刻結束動畫 | B16 接上時處理 |

---

## 23. 🆕3.0 中斷狀態 `GameManager`（擁有者：A；✅A23 完成）

| 成員 | 說明 |
|---|---|
| 🆕3.0 `bool IsInterrupted { get; }` | 目前有沒有任何系統申請中斷。**和 `IsTimerPaused` 完全相同**（同一份 key 清單） |
| 🆕3.0 `void SetInterrupted(string key, bool interrupted)` | **和 `SetTimerPaused(key, …)` 完全相同**。用自己的 key；所有 key 都放開才結束；同一個 key 重複申請不會疊加、也不會覆蓋別人的 key |
| 🆕3.0 `event Action<bool> OnInterruptChanged` | 進入（true）／離開（false）中斷時。和 `OnTimerPausedChanged` 同一時間觸發。**B25 環境對話監聽這個** |
| 🆕3.0 `IReadOnlyCollection<string> InterruptKeys { get; }` | 【開發者工具】= `TimerPauseKeys` |
| 🆕A23 `float GetInterruptDuration(string key)` | 【開發者工具】這個 key 已經中斷幾秒（Esc 暫停不算）；沒有在中斷時回傳 0 |
| `SetTimerPaused`／`IsTimerPaused`／`OnTimerPausedChanged`／`TimerPauseKeys` | **保留、不加 Obsolete**（DECISIONS 3.0-D8）。新程式請用新名稱 |

**🆕A23 防呆（Console 黃字，不會報錯）**
- 同一個 key 中斷超過 **60 秒**（GameManager Inspector「中斷狀態防呆」可調，Esc 暫停的時間不算）→ 印一次警告，寫出 key。遊戲結束（`Ended`）後不檢查；Inspector「不檢查的 key」預設只有 `"BossDefeated"`。
- 解除一個沒有在中斷的 key（重複解除、key 打錯）→ 印警告。**舊名稱 `SetTimerPaused` 也會**。請只在自己真的申請過之後才解除。
- key 是空字串 → 印警告並忽略。
- 重新載入場景時 GameManager 是新的，所有 key 自動清空。

### 🆕A23 輔助元件 `InterruptWhileActive` `Scripts/Core/InterruptWhileActive.cs`（擁有者：A）
掛在任何 GameObject 上：**物件啟用 → 自動申請中斷；停用或刪除 → 自動解除**。key 自動產生（`前綴#唯一編號`，前綴預設是物件名稱，Inspector「Key Label」可改），不會和別人重複。

| 成員 | 說明 |
|---|---|
| `string Key { get; }` | 這個元件用的 key |
| `bool IsInterrupting { get; }` | 現在是否真的在中斷中 |

| 情況 | 用哪個 |
|---|---|
| 中斷期間 = 某個物件開著的期間（對話框、選項框、旁白、小互動、道具取得畫面、就診紀錄的面板；過場用的物件） | **掛 `InterruptWhileActive`**：不用寫程式、不會忘記解除 |
| 中斷期間和物件開關不一致（傳送協程只有淡入淡出那幾秒、要等這一幀結束才解除、同一個物件一直開著但要中斷好幾次） | **直接呼叫 `SetInterrupted(自己的 key, true／false)`** |

- 只負責中斷，**不會鎖玩家操作、不會解鎖游標**：那兩件事照舊用 `PlayerController.SetControlLock(自己的 key, true)`。
- 面板一開始就是啟用狀態，在場景載入時就會中斷；只在需要的時候才打開。
- 同一個系統不要「掛元件」又「自己呼叫」，選一種就好。

**中斷期間會停的東西**（現有程式已經全部看 `IsTimerPaused`，所以 A23 只要補缺的）：
| 系統 | 中斷時 | 現況 |
|---|---|---|
| 用時 | 不增加 | ✅ 已有 |
| 暴露值、HP（不扣也不回） | 不變 | ✅ 已有 |
| 拒絕機制：全城每秒 +2、補生成菸怪計時、台詞備用計時 | 停 | ✅ 已有 |
| 空檔 20 秒倒數 | 停 | ✅ 已有 |
| BOSS（狀態計時、菸圈、回血）、QTE 倒數 | 停 | ✅ 已有 |
| E 互動、使用道具、數字鍵 | 沒反應 | ✅ 已有（數字鍵 ✅A26 照同一個條件） |
| 環境對話 | 不觸發、已顯示的淡出 | 🆕3.0 B25 讀 `IsInterrupted`、監聽 `OnInterruptChanged` |
| 動態提示的冷卻 | 停 | 🆕3.0 A29 |

**誰申請、用什麼 key**（每個系統自己的 key，不共用）：
| key | 誰 | 期間 |
|---|---|---|
| `"Dialogue"` | C DialogueUI | 對話框 |
| `"HelpPrompt"` | C HelpPromptUI | 舊「要幫忙嗎？」視窗（改用 ChoiceUI 後不再出現） |
| 🆕3.0 `"Choice"` | C ChoiceUI | 選項框 |
| 🆕3.0 `"Narration"` | C NarrationUI | 旁白、字幕 |
| 🆕3.0 `"MiniGame"` | C MiniGameHost | 小互動 |
| 🆕3.0 `"ItemAcquired"` | C ItemAcquiredUI | 道具取得畫面 |
| 🆕3.0 `"MedicalRecord"` | C MedicalRecordUI | 就診紀錄 |
| `"Teleport"` | B StoryTeleporter | 淡入淡出傳送（🆕A23 檢查：StoryTeleporter 目前**還沒**申請，請 B 補上） |
| `"Cutscene"` | B | 過場（BOSS 登場、結局、故事中的演出） |
| 🆕A27 `"BossIntroSkip"` | A PhaseManager | 按左鍵跳過登場後鎖住操作一幀（只用 `SetControlLock`，不暫停計時） |
| 🆕3.0 `"Prologue"` | B PrologueSequence | 序章、第一幕（Opening 狀態本來就不計時，這個 key 讓環境對話也停） |
| `"BossDefeated"` | A GameManager | 打倒 BOSS 後（結局期間） |
| 🆕A23 `"DevTestA"`、`"DevTestB"` | A DevHotkeys（I、U 鍵） | 開發者測試用 |
| 🆕A23 `物件名稱#編號` | 掛了 `InterruptWhileActive` 的物件 | 物件啟用期間（上面的固定 key 可以改成掛元件，DevOverlay 會顯示自動 key） |

- 中斷期間 C 的 UI 照常用 `PlayerController.SetControlLock(自己的 key, true)` 鎖操作、解鎖游標（兩件事分開申請，和現在一樣）。
- Esc 暫停選單是另一件事（`Time.timeScale = 0`、`State == Paused`），不算中斷；需要「暫停或中斷都停」的系統兩個都要看。

---

## 24. 🆕3.0 序章與開場（A：RouteManager；B：PrologueSequence、OpeningSequence；C：ChoiceUI、NarrationUI）

### `RouteManager`（擁有者：A）新增
| 成員 | 說明 |
|---|---|
| 🆕3.0 `static bool HasSeenPrologue { get; }` | **這次開遊戲後看過序章與第一幕了沒**。static：**重新載入 GameScene 後還記得** |
| 🆕3.0 `static void MarkPrologueSeen()` | 【給 B 的 PrologueSequence】第一幕講完、要跳出接受／拒絕選擇的那一刻呼叫 |
| 🆕3.0 `static void ClearPrologueSeen()` | 【只給 GameManager】`ReturnToMainMenu()` 時清除；每次按 Play 也會清（`RuntimeInitializeOnLoadMethod`） |

| 情況 | `HasSeenPrologue` | B 的 PrologueSequence 要做的事 |
|---|---|---|
| 主選單 → 開始遊戲（第一次） | false | 播序章旁白 → 第一幕 → `MarkPrologueSeen()` → 選擇 |
| 接受路線暈倒 → 重新載入 | true | **直接跳到選擇**（不播序章、第一幕）|
| 結算／暫停選單「重新開始」 | true | **直接跳到選擇**（DECISIONS 3.0-D5）|
| 回主選單後再開始 | false（已清除） | 重播序章 |
| 從第三階段重新挑戰（`Phase3Checkpoint.IsRetryPending`） | — | 什麼都不播（現有規則） |

### 開場流程（取代 C2OpeningDialog）
- 選擇改用 **ChoiceUI**：B 的 PrologueSequence 在第一幕結束時 `ChoiceUI.Instance.Show(提問, ["接受", "拒絕"], i => RouteManager.Instance.ChooseRoute(i == 0 ? AcceptSmoke : RefuseSmoke))`（選項文字放在 C 的台詞資料）。
- `RouteManager.ChooseRoute`／`NotifyOpeningFinished`／`OnRouteChosen`／`OnOpeningFinished` 不變；接受路線結束照舊由 RouteManager 重新載入。
- 拒絕路線（B19）：朋友點菸 → **煙化成第一隻小菸怪**（就是 `TutorialManager.TutorialMonster`，B 的演出可以讓它從朋友的煙裡出現）→ 畫面變灰 → 字幕（`NarrationUI`，Subtitle）→ 車庫門開好 → `NotifyOpeningFinished()` → 新手教學。
- 序章、第一幕期間：`GameManager.SetInterrupted("Prologue", true)`、`PlayerController.SetControlLock("Prologue", true)`；第一幕「只能用滑鼠看」→ B 用 `SetActionLocked`（鎖 Move、Jump、Run、Attack、Interact、UseItem、ViewToggle，保留 Look）。

---

## 25. 🆕3.0 故事事件的步驟序列（擁有者：B，B20；`Scripts/NPC/`；✅I5 依 B 的實作定案）

> 這節是 B 的類別，I5（2026-12-12）照 B 實際的 `StoryEventData.cs` 更新。**A 只看 `PhaseManager` 的回報**，不讀這些資料。

### (a) 資料 `StoryEventData`（ScriptableObject）
```csharp
public class StoryEventData : ScriptableObject {
    public int EventIndex;                // 0／1／2（和 PhaseManager 相同，不要再用 1–3）
    public string Title;                  // HUD 任務名稱，例如「《我們不是朋友嗎？》」
    public List<StoryStep> Steps;         // 依序執行
}

public enum StoryStepType {
    Dialogue,      // 對話：DialogueUI.Show(Dialogue, 完成)
    Narration,     // 旁白／字幕：NarrationUI.Show(Narration, 完成)
    Choice,        // 選項：ChoiceUI.Show(Prompt, 選項文字, i => …)
    Teleport,      // 淡入淡出傳送到 TargetId 指的地點（StoryTeleporter）
    MiniGame,      // 小互動：MiniGameHost.Play(MiniGame, 完成)
    ClearMonsters, // 在 TargetId 的出生點生成 MonsterCount 隻（MonsterGroup.StoryEvent，淨化 0），全部打倒才完成
    Interact,      // 等玩家對 TargetId 的物件按 E（物件實作 IInteractable；提示文字 = InteractPrompt）
    MedicalRecord, // 就診紀錄：MedicalRecordUI.Show(Record, 完成)
    SceneAction,   // 場景演出（結局：爸爸走向吸菸室、阿公走向巷口…）：B 的地點腳本依 ActionId 播放，播完才完成
    RewardTalk,    // 交付：NPC 頭上獎勵圖示＋提示「○○似乎有東西想交給你」→ 等玩家對 NPC 按 E
    GiveItem,      // ItemRewards.Grant(RewardItem, 完成)：加進背包＋道具取得畫面，畫面關掉才完成
    ReturnToStreet, // 傳送回街道 → PhaseManager.ReportEventCompleted(EventIndex)
    ApproachTarget, // 🆕I5（B 新增）等玩家走近 TargetId（距離 ApproachDistance，預設 4 公尺）
    Notice,         // 🆕I5（B 新增）確認提示視窗（Prompt＝標題、InteractPrompt＝內文；故事三「獲得家傳藏寶圖」，B 的暫代畫面）
    VolumeMiniGame  // 🆕I5（B 新增）故事三：抓時機按空白鍵把阿公手機音量調小（B 自己宣告中斷 "VolumeMiniGame"，DECISIONS 3.0-D34）
}

[Serializable] public class StoryStep {
    public StoryStepType Type;
    public string TaskHint;               // 這一步的任務提示（空白 = 不改）；用 TaskHint.SetTask("StoryEvent", …)
    public DialogueData Dialogue;         // Dialogue、RewardTalk 之後的對話
    public NarrationData Narration;       // Narration
    public string Prompt;                 // Choice 的提問（可空白）
    public List<StoryChoiceOption> Options; // Choice
    public MiniGameType MiniGame;         // MiniGame
    public MedicalRecordData Record;      // MedicalRecord
    public string TargetId;               // Teleport／ClearMonsters／Interact／RewardTalk／ApproachTarget／SceneAction 的場景物件 id（見 c）
    public string InteractPrompt;         // Interact／RewardTalk 的按 E 提示；Notice 的內文
    public float ApproachDistance = 4f;   // ApproachTarget
    public NpcIconState IconState;        // RewardTalk 的頭上圖示
    public int MonsterCount;              // ClearMonsters（I5 起三段故事都不用）
    public string ActionId;               // SceneAction
    public ItemType RewardItem;           // GiveItem
    public Texture2D Image;               // 🆕D12（2026-12-15，A 經授權修改 B 的檔案）Notice 提示視窗顯示的圖片（故事三＝家傳藏寶圖）；留空不顯示。由 A 的選單 `Tools/Smokee/A - D12 藏寶圖圖片設定到故事三` 填入
}

public enum StoryChoiceOutcome { Continue, Accept, Refuse }
[Serializable] public class StoryChoiceOption {
    public string Text;                   // 按鈕文字
    public DialogueData Response;         // 選了之後的回應台詞（可空）
    public StoryChoiceOutcome Outcome;
}
```
- `Accept` → `PhaseManager.ReportEventAccepted(n)` → 播 Response → 下一步。
- `Refuse`（只有故事二、三的資料會用）→ 播 Response → `PhaseManager.ReportHelpRefused(n)` → **停在這一步**；NPC 跟著玩家、實作 `IInteractable`「按 E 和○○說話」→ 按 E **重新執行同一個 Choice 步驟**（再拒絕 → 再呼叫一次 `ReportHelpRefused(n)`）。
- `Continue` → 只播 Response，不回報 A（故事一第四幕的兩個選項、故事三第二次選項）。故事一第一次選項 A、B **都是 `Accept`**（見下方故事一修正）。
- **每個步驟都有完成回呼**：Director 對每一步呼叫 `Run(step, onDone)`，`onDone` 只呼叫一次才進下一步。C 的 UI 都提供 `onFinished／onClosed／onSelected` 回呼。

### (b) Director 的回報（A 只看這三個）
| 時機 | 呼叫 |
|---|---|
| 選項選 `Accept`（故事一也是：選完 A 或 B 之後都要接下任務，故事一的資料兩個選項都是 Accept） | `PhaseManager.ReportEventAccepted(n)` |
| 選項選 `Refuse`（故事二、三） | `PhaseManager.ReportHelpRefused(n)` |
| `ReturnToStreet` 傳送回來之後 | `PhaseManager.ReportEventCompleted(n)`（A 加淨化 100、開始空檔或給藏寶圖） |

> 故事一修正：選項 A、B **都設成 `Accept`**（B 只是回應台詞不同），這樣才會呼叫 `ReportEventAccepted(0)`。

### (c) 場景物件 id
- B 在故事地點放 🆕3.0 `StoryActorMarker`（B 的元件，欄位 `string Id`），Director 用 id 找 Teleport 目的地、菸怪出生點、E 互動物件、交付 NPC。名稱由 B 決定。
- 🆕I5：NPC 的 marker 由 Director 與 `StoryLocationController` 按 Play 時自動掛上（`Story1_Boy`、`Story1_Dad`、`Story2_Girl`、`Story2_Friends`、`Story3_Grandma`、`Story3_Grandpa`），GameScene 不用手動放。

### (d0) 🆕I5 注意：B 用「反射」呼叫 C 的 UI
Director、PrologueSequence、OpeningSequence 用**類別名稱＋方法名稱＋參數型別**在執行時找 C 的方法（C 還沒合併時不會紅字）。因此 **C 改下列方法的名稱或參數時不會出現編譯錯誤，只會默默退回 B 的暫代畫面**，改之前一定要先通知 B：
`ChoiceUI.Show(string, IReadOnlyList<string>, Action<int>)`、`NarrationUI.Show(NarrationData, Action)`、`NarrationUI.Show(IReadOnlyList<string>, NarrationStyle, Action)`、`MiniGameHost.Play(MiniGameType, Action)`、`MedicalRecordUI.Show(MedicalRecordData, Action)`、`NpcStatusIcon.SetState(NpcIconState)`（I5 已逐一比對，全部一致）。

### (d) 三段故事的步驟（給 B21–B23 參考，台詞內容在 C25 資料）
- 故事一：RewardTalk(小男孩求救) → Dialogue → Choice(A=Accept／B=Accept) → Teleport → MiniGame(Coloring) → Dialogue → 🆕ANI04 **ApproachTarget(Story1_Dad，「和小男孩一起去找爸爸。」) → Dialogue(爸爸) → Interact(Story1_Dad，「靠近爸爸，按下 E 捏熄菸蒂。」) → SceneAction(PlayerSnuff) → Dialogue(遞畫)**（DECISIONS 3.0-D43）→ Choice(Continue×2) → Dialogue → SceneAction(爸爸走向吸菸室) → RewardTalk(小男孩) → Dialogue → GiveItem(貼片) → ReturnToStreet
- 故事二：RewardTalk(女孩) → Dialogue → Choice(Accept／Refuse，**選項文字待 C25 補**) → Teleport → Interact(和朋友們對話) → Dialogue → MiniGame(WordRebuild) → Dialogue → Interact(按 E 查看就診紀錄) → MedicalRecord → Dialogue → SceneAction(朋友 A 走向吸菸室) → RewardTalk(女孩) → Dialogue → GiveItem(口嚼錠) → ReturnToStreet
- 故事三：RewardTalk(老奶奶) → Dialogue → Choice(Accept／Refuse) → Teleport → Dialogue → MiniGame(PhotoAlbum) → Dialogue → ApproachTarget(阿公) → Narration(字幕) → Dialogue → Interact(阿公) → **VolumeMiniGame（空白鍵）** → Dialogue → **MiniGame(AlbumFlip)** → Dialogue → SceneAction(阿公走向巷口) → **RewardTalk(老奶奶)**（DECISIONS 3.0-D3 新增）→ Notice(獲得家傳藏寶圖) → ReturnToStreet（藏寶圖由 PhaseManager 在 `ReportEventCompleted(2)` 給）。🆕I5：取消 ClearMonsters(3)、轉小音量改空白鍵（DECISIONS 3.0-D33、D34）

---

## 26. 🆕3.0 拒絕機制（故事二、三）分工

| 項目 | 唯一來源／負責 |
|---|---|
| 「現在是不是拒絕中」 | **`PhaseManager.IsHelpRefused`**＋`OnHelpRefusedChanged(bool)`（A）。`SmokeSource.RefusalActive` 只是 PhaseManager 同步過去的副本，給菸怪判斷「無法消除」用，**只有 PhaseManager 能設定** |
| 開始／結束 | B 呼叫 `ReportHelpRefused(n)`／`ReportEventAccepted(n)`；進入第三階段時 A 自動結束 |
| 全城暴露值每秒 +2 | A `ExposureSystem`（只看 `IsHelpRefused`，中斷、暫停時停；在煙霧裡取煙霧速度與 +2 較大者）— ✅A25 |
| 每 3 秒補生成菸怪、最多 15、淡入；接受後淡出刪除 | A `RefusalMonsterSpawner`（已完成；🆕3.0 生成時設 `Group = Refusal`、淨化 0）|
| 菸怪「無法消除」與「打不動」回饋 | B `SmokeMonster.TakeHit`：`SmokeSource.IsIndestructible` 為 true → 播回饋、不算次數、return（B24）。A 的 `HitInfo.Blocked` 也會是 true，B27 可以用 |
| 打不掉的外觀、淡出 | B（監聽 `SmokeSource.OnRefusalStateChanged`；淡出由 A 的 spawner 調透明度，B 可加粒子） |
| NPC 台詞 → 警告字幕 | A 發 `OnRefusalNpcLine(n, 台詞)` → B 讓 NPC 說 → `NotifyRefusalNpcLineFinished()` → A 顯示警告（Toast）|
| NPC 跟隨、按 E 再問一次 | B（第 25 節 Refuse） |
| 不顯示任務提示 | A、B 都不設（B 的 Director 拒絕時 `TaskHint.ClearTask("StoryEvent")`）|
| 補生成的菸怪不計進度 | 淨化 0（`Group = Refusal`，✅A24 由 RefusalMonsterSpawner 設定）、不會被打倒；空檔清怪計數**不要算 `Group == Refusal`**（B 的 spawner 只算自己這次生成的 2 隻，本來就不會算到） |

- 🆕3.0 B 的 `SmokeMonster` 要提供 `MonsterGroup Group { get; set; }`：✅A24 已加（A 代改，經 A 同意）。

---

## 27. 🆕3.0 打擊回饋與玩家設定（擁有者：A，A28；`Scripts/Combat/`、`Scripts/Core/GameSettings.cs`）

### `PlayerAttack` 新增
| 成員 | 說明 |
|---|---|
| `event Action<IHittable, Vector3> OnHit` | 不變（保留相容；現在沒有人監聽） |
| 🆕3.0 `event Action<HitInfo> OnHitResolved` | ✅A28 **每次命中**（打到東西才觸發，揮空不觸發；`Blocked` 也會觸發）。🆕A28 噴霧打中 BOSS 也會觸發（`Source == Spray`、`IsBoss == true`）。**B27 菸怪粒子、消散聽這個**（`!info.IsBoss`；🆕A28 閃白與後退改由 A 的 HitReaction 做，B 不用做）；C26 不用聽 |
| 🆕A28 `void ReportSprayHit(HitInfo info)` | **只給 A 的 PlayerEffects 呼叫**：噴霧打中 BOSS 時經由 OnHitResolved 發出（自動設 `Source = Spray`）。B、C 不要呼叫 |
| `event Action OnAttack` | 不變：每次揮擊（揮空音效、動畫） |

- `Damage`：菸怪 1；BOSS 近戰 = 🆕3.0 `BossHealth.MeleeDamage`（Inspector 近戰傷害）；🆕A28 噴霧 = 實際扣到的血。`Blocked`：菸怪 `SmokeSource.IsIndestructible`、BOSS 近戰 🆕3.0 `BossHealth.CanTakeMeleeHit == false`（天上、還沒開戰、已打倒）；🆕A28 噴霧沒扣到血（還沒開戰、已打倒、中斷）。
- 🆕A28 近戰的 `Blocked`、`Damage` 是在 `TakeHit` **之前**算的；事件在 `TakeHit` **之後**發出。菸怪最後一下被打倒時 `TargetComponent` 這一幀還在，下一幀可能已刪除，B27 用之前請先檢查 null。

### `BossHealth` 新增
| 成員 | 說明 |
|---|---|
| 🆕3.0 `float MeleeDamage { get; }` | 近戰每下傷害 |
| 🆕3.0 `bool CanTakeMeleeHit { get; }` | 現在近戰打得到嗎 |
| 🆕3.0 `Vector3 DamageNumberPoint { get; }` | 傷害數字要冒出來的位置（碰撞體上方，跟著體型）→ C26 |
| `OnBossDamaged(實際傷害, 來源)` | 不變 → **C26 傷害數字**（近戰 −3、噴霧 −7.5）；B 閃白 |

### 🆕3.0 `HitFeedback` `Scripts/Combat/HitFeedback.cs`（A，掛在 Player 上；✅A28）
> 🆕A28：Player 身上沒掛時，`PlayerAttack` 會在執行時自動加上（用預設值），**GameScene 不用改**。想調數值再手動掛到 Player。
| 成員 | 說明 |
|---|---|
| `static HitFeedback Instance` | |
| `event Action<float, DamageSource> OnPlayerHitFeedback` | 玩家被 BOSS 的菸圈、物理攻擊打中時（DECISIONS 3.0-D10；暴露值扣血不觸發）→ **C 的 HP 條震動** |
| `bool IsHitStopping { get; }` | 頓幀中（開發者工具） |
| 🆕A28 `string LastHitText { get; }` | 最近一次命中的目標與位置（開發者工具） |

- 打到菸怪（`!IsBoss && !Blocked`）：頓幀 0.05 秒（`Time.timeScale` 暫時降到 Inspector `_hitStopTimeScale`，用真實時間計時；**暫停選單打開時不碰 timeScale**）＋ `CameraShake.Shake(0.1 秒, 小)`。打到 BOSS（近戰或噴霧）：不震、不頓（DECISIONS 3.0-D9）。
- 🆕A28 頓幀的安全規則：只在 `GameManager.State == Playing`、沒有中斷、`timeScale == 1` 時開始；連續命中只延後結束時間、不疊加；頓幀中被暫停 → 放棄頓幀、不碰 timeScale；結束時只有 timeScale 還是頓幀值才改回 1（不會把暫停中的遊戲恢復）；遊戲結束時恢復 1。
- 🆕A28 用時不受頓幀影響：`GameManager` 的用時改用真實時間累加（DECISIONS 3.0-D23）。
- 玩家受擊（`PlayerHealth.OnDamaged` 來源 `SmokeRing`／`BossMelee`）：🆕A28 **不閃紅**（DECISIONS 3.0-D25），只有比命中菸怪大的震動（0.2 秒／0.15 公尺）＋`OnPlayerHitFeedback`。
- 🆕A28 震動強度設為 0 時：**只關鏡頭震動**，頓幀、目標閃白照常（DECISIONS 3.0-D24）。

### 🆕A28 `HitReaction` `Scripts/Combat/HitReaction.cs`（A，掛在 Player 上；沒掛時 PlayerAttack 執行時自動加上）
被打中的目標的反應（監聽 `OnHitResolved`，沒有公開成員給別人呼叫）：
- **閃白**：菸怪（近戰）、BOSS（近戰或噴霧）被打中時全身閃白 0.1 秒（打開材質自發光 `_EMISSION`；材質沒有自發光就直接換成白色）。粒子、線、拖尾不閃。取代 B 的 BossVisualFeedback 閃紅（A28 代改停用）與 B27 的菸怪閃白（DECISIONS 3.0-D27）。
- **後退**：菸怪用 CharacterController 往打擊方向推開 0.3 公尺（0.1 秒，不穿牆，之後自己走回遊走範圍）；🆕A28 修正：BOSS **本體真的後退** 0.3 公尺（0.1 秒，`BossController.ApplyKnockback`，不穿過建築、不超出移動範圍、**不彈回**），之後停在新位置（DECISIONS 3.0-D28）。之後加受擊動畫時可把距離設 0 關掉。
- **被擋下**（`Blocked`：拒絕期間打不動的菸怪、在天上被近戰打到的 BOSS）→ **不閃白、不後退**（DECISIONS 3.0-D29）。B 的 SmokeMonster 原本的「放大 1.15 倍」受擊效果保留。

### 🆕3.0 `CameraShake` `Scripts/Combat/CameraShake.cs`（A，自動掛到 Main Camera；✅A28）
> 🆕A28 做法：排在 PlayerController 之後執行（`DefaultExecutionOrder(10000)`），在鏡頭位置上另外加一層隨機位移；下一幀 PlayerController 會重新放好鏡頭，所以結束後一定回到正確位置。B 的過場鏡頭（`SetCameraOverride`）也可以震。
| 成員 | 說明 |
|---|---|
| `static CameraShake Instance` | |
| `void Shake(float duration, float amplitude)` | 任何人都可以呼叫（B 的 BOSS 落地也可以）。實際幅度 × `GameSettings.CameraShakeIntensity`；強度 0 時不震；暫停中不震。duration 是真實秒數；正在震時只有更強的才會取代（不疊加） |
| 🆕A28 `static CameraShake EnsureOnMainCamera()` | 確保 Main Camera 上有 CameraShake 並回傳（找不到 Main Camera 回傳 null）。呼叫範例：`CameraShake.EnsureOnMainCamera()?.Shake(0.3f, 0.2f);` 也可以先檢查 `CameraShake.Instance != null` |
| 🆕A28 `bool IsShaking { get; }` | 震動中（開發者工具） |

### 🆕3.0 `GameSettings` `Scripts/Core/GameSettings.cs`（A，static class；DECISIONS 3.0-D11）
```csharp
public static class GameSettings {
    public static float CameraShakeIntensity { get; set; }   // 0–1，預設 1；0 = 關閉；PlayerPrefs 存檔
    public static float MasterVolume { get; set; }           // 0–1，預設 1；設定時套用 AudioListener.volume
    public static event Action OnSettingsChanged;
}
```
- **C29 的設定介面只讀寫這裡**，不要另外存一份；主選單、暫停選單都可以用（static，換場景還在）。
- 🆕A28 C29 範例：滑桿 `slider.value = GameSettings.CameraShakeIntensity;`，改變時 `GameSettings.CameraShakeIntensity = slider.value;`（自動存檔並觸發 `OnSettingsChanged`，CameraShake 會立刻套用）。0 = 關閉。
- 🆕A28 開發者鍵 **H**：震動強度 1 → 0.5 → 0 循環（會真的寫進 PlayerPrefs）。

> A28 狀態（2026-12-11）：`HitFeedback`、`CameraShake` 已完成，`OnHitResolved` 已開始觸發（近戰＋噴霧打中 BOSS）。

---

## 28. 🆕3.0 `BossHintDirector` `Scripts/Boss/BossHintDirector.cs`（擁有者：A，A29；掛在 GameManager 物件上）

| 成員 | 說明 |
|---|---|
| `static BossHintDirector Instance` | |
| `event Action<BossHintId> OnHintRequested` | **C 的 DynamicHintUI 監聽** → 依 C 的提示資料顯示（一次一則、後到排隊，**排隊只在 C**；A 只決定要不要送出）|
| `event Action<SmokerNPC> OnNearbySmokerChanged` | 玩家 2 公尺內（水平，讀 `SmokerNPC.SnuffDistance`，和捏熄判定距離一致）最近的**還在抽菸**的 NPC；離開時 null → **C24 在 NPC 頭上顯示「[E] 連打熄菸」**。🆕A29 QTE 進行中、中斷、暫停、BOSS 戰以外都送 null |
| 🆕A29 `bool IsFightActive` | BOSS 戰進行中（開戰之後、BOSS 被打倒或遊戲結束之前） |
| `bool HasShown(BossHintId id)` | 這場 BOSS 戰顯示過了沒（開發者工具） |
| 🆕A29 `int GetShownCount(id)`／`int GetMaxCount(id)`／`float GetCooldownRemaining(id)` | 【開發者工具】已顯示次數、一場最多幾次（0 = 不限）、冷卻剩餘秒數 |
| `void DevRequest(BossHintId id)` | 【只給 DevTools】強制發一次（不管次數與冷卻，但會算一次） |
| 🆕A29 `void DevClearRecord()` | 【只給 DevTools】清除次數與冷卻（開發者鍵 **Y**） |

| 提示 | 監聽 | 次數與冷卻（Inspector，✅A29，DECISIONS 3.0-D29） |
|---|---|---|
| BattleStart | `PhaseManager.OnBossFightStarted` → 1 秒後（中斷、暫停時不計時） | 每場 1 次 |
| AttackWhileSmoking | `BossHealth.OnBossDamaged`（來源 PlayerMelee／Spray）且 `SmokerNPC.SmokingCount > 0` | **每場最多 3 次，每次間隔冷卻 5 秒** |
| BossLanded | `BossController.OnStateChanged(Ground)` | 每場 1 次（Final 不算） |
| HitBySmokeRing | `PlayerHealth.OnDamaged`（來源 SmokeRing／SmokeCannon；**BossMelee 不算**） | **每場 1 次**（冷卻欄位 5 秒保留） |
| SmokeZonesDense | 每 0.25 秒檢查 `ClearableSmoke.CountInRadius(玩家, 15) >= 3`，而且背包有口嚼錠（`Inventory.GetCount`） | 每場 1 次；沒有口嚼錠就不提示 |
| LowHp | 每 0.25 秒檢查 HP < 50%，而且背包有貼片 | 每場 1 次；沒有貼片就不提示 |
| AllSnuffed | 🆕A29 `SmokerNPC.OnAnySnuffed` 且 `SmokingCount == 0`（最後一位被捏熄的瞬間） | 每場 1 次 |

- 只在 BOSS 戰中（`OnBossFightStarted` 之後、`OnBossDefeated`／`OnGameEnded` 之前）運作。
- 🆕A29 **不送新提示的時候**：中斷（`IsInterrupted`）、Esc 暫停、**QTE 進行中**（`SmokerNPC.ActiveQte != null`）、遊戲結束。冷卻與開戰延遲在中斷、暫停時停（QTE 期間照常計時）。
- 🆕A29 **不補顯示**：一次性事件（被打中、攻擊 BOSS、降落、最終局面）在不能送的期間發生就丟掉；持續狀態（低血量、煙霧區密集）每 0.25 秒檢查，恢復後條件還成立就會出現。
- **重新挑戰時全部重播**（DECISIONS 3.0-D12）：重新載入場景後紀錄自然清空，不存進 `Phase3Checkpoint`。✅A19 確認：不用呼叫任何清除方法。
- 提示文字、顯示位置、秒數、要閃哪一格**放在 C 的資料**（第 29 節 DynamicHintData，C 已建立 7 個 `Hint_*.asset`）；次數、冷卻、門檻放在 A 的 Inspector。
- 🆕A29 Inspector：`_rules`（每列：提示編號、最多次數、冷卻秒數；列表沒有的提示當作「1 次、沒有冷卻」）、`_battleStartDelay` 1、`_denseRadius` 15、`_denseCount` 3、`_lowHpRatio` 0.5、`_stateCheckInterval` 0.25、`_playerHealth`（沒拖會自動找）。

> A29 狀態（2026-12-11）：✅ 完成。**場景要掛**：BossHintDirector 掛在 GameManager 物件上；C 的 DynamicHintUI、NearbySmokerUI 也要在場景裡（GameScene 由 B 掛）。

---

## 29. 🆕3.0 C 擁有、A 需要知道的 UI（擁有者：C；`Scripts/UI/`、🆕 `Scripts/MiniGames/`）

> C 的類別 A **不建空殼**，由 C 的任務建立；名稱、參數照這節寫。

### 🆕3.0 `ChoiceUI`（C，C18；`Scripts/UI/`）
| 成員 | 說明 |
|---|---|
| `static ChoiceUI Instance` / `bool IsShowing` | |
| `void Show(string prompt, IReadOnlyList<string> options, Action<int> onSelected)` | 2～3 個選項（prompt 可空）；**滑鼠點擊**選擇；回傳第幾個（0 起算）|
- 顯示期間 `SetInterrupted("Choice", true)`、`SetControlLock("Choice", true)`；開場與故事共用。

### 🆕3.0 `NarrationUI`（C，C18）
| 成員 | 說明 |
|---|---|
| `static NarrationUI Instance` / `bool IsShowing` | |
| `void Show(NarrationData data, Action onFinished)` | 依資料逐行顯示，全部結束呼叫 onFinished |
| `void Show(IReadOnlyList<string> lines, NarrationStyle style, Action onFinished)` | 不用資料檔 |
- 🆕3.0 `NarrationData`（ScriptableObject，C）：`List<string> Lines`、`NarrationStyle Style`（`FullScreen` 序章字卡／`Subtitle` 字幕）、`float SecondsPerLine`（0 = 點擊才下一行）。
- 顯示期間 `SetInterrupted("Narration", true)`。

### 🆕3.0 `ItemAcquiredUI`（C，C19）
- 監聽 `ItemRewards.OnItemPresentRequested(type, onClosed)` → 顯示圖片、名稱、衛教說明、「使用時應依照醫療專業人員或產品使用說明正確使用」；貼片、口嚼錠加「此道具將於第三階段使用。」→ **滑鼠點擊關閉**（DECISIONS 3.0-D3）→ 呼叫 onClosed。
- 資料：`HealthItemData` 加欄位 🆕3.0 `string AcquiredTitle`、`string EducationText`、`bool ShowPhase3Note`（C 的檔案）。
- 顯示期間 `SetInterrupted("ItemAcquired", true)`、`SetControlLock("ItemAcquired", true)`。

### 🆕3.0 `MedicalRecordUI`（C，C19）
- `static Instance`；`void Show(MedicalRecordData data, Action onClosed)`；**滑鼠點擊關閉**。
- 🆕3.0 `MedicalRecordData`（ScriptableObject，C）：日期、症狀、醫生建議（虛構）。
- 顯示期間 `SetInterrupted("MedicalRecord", true)`、`SetControlLock("MedicalRecord", true)`。

### 🆕3.0 `MiniGameHost`（C，C20；🆕3.0 `Scripts/MiniGames/`）
| 成員 | 說明 |
|---|---|
| `static MiniGameHost Instance` / `bool IsPlaying` / `MiniGameType? Current` | |
| `void Play(MiniGameType type, Action onFinished)` | 打開對應的小互動 Prefab；完成後關閉、呼叫 onFinished |
| `event Action<MiniGameType> OnMiniGameStarted` / `event Action<MiniGameType> OnMiniGameFinished` | |
- **由 MiniGameHost 宣告中斷**：`SetInterrupted("MiniGame", true)`、`SetControlLock("MiniGame", true)`（解鎖游標），結束時放開。各小互動自己不用宣告。
- 找不到該種類的 Prefab 時：印黃色警告、**立刻呼叫 onFinished**（故事流程不會卡住）。
- 小互動沒有倒數、沒有失敗；操作只用滑鼠（**不要讀 E**）。
- 🆕3.0 `AlbumFlip`（DECISIONS 3.0-D4）【待 C 確認】：顯示整理好的相簿 → 播翻頁動畫 → 依資料播 4 句對話（DialogueUI）→ 關閉。不用玩家操作翻頁（點擊只用來翻對話）。
- 小互動設定（詞組、照片、年份、回憶台詞）放在 C 的 ScriptableObject。

### 🆕3.0 `DynamicHintUI`（C，C23）
| 成員 | 說明 |
|---|---|
| `static DynamicHintUI Instance` | |
| `void Show(BossHintId id)` | 依資料顯示；一次一則，後到的排隊；**不暫停戰鬥** |
- 監聽 `BossHintDirector.OnHintRequested` → `Show(id)`。
- 🆕3.0 `DynamicHintData`（ScriptableObject，C）：每個 `BossHintId` 一筆：`string Text`、`HintStyle Style`（`TopBanner`／`Short`／`CenterBubble`／`CenterAlert`）、`float Seconds`、`int FlashSlot`（0 不閃，1／2／3 閃快捷欄那一格）。**提示文字只放這裡，不寫死在程式**。
- 收到 `GameManager.OnPhase3Retry` 清空排隊。

### 🆕A27 「按左鍵跳過」提示（C）
- 監聽 `PhaseManager.OnBossIntroSkipHintChanged(bool)`：true → 畫面**右下角**顯示「按左鍵跳過」；false → 隱藏。只有重新挑戰時的 BOSS 登場會出現。
- **只顯示文字，不要自己讀左鍵**（左鍵由 A 的 PhaseManager 讀）。放在哪個 UI（例如 HUD 或 DynamicHintUI）由 C 決定。
- C 接上前 A 會用 Toast 暫代。

### 🆕3.0 `HotbarUI`（C，C23）— 資料來源
| 要顯示的 | 讀哪裡 |
|---|---|
| 出現時機 | `PhaseManager.OnBossFightStarted` 從下方滑入（DECISIONS 3.0-D13）；`OnPhase3Retry` 隱藏。第一、二階段照舊顯示 InventoryUI |
| 各道具數量 | `Inventory.GetCount(type)`、`OnInventoryChanged` |
| 能不能用（半透明） | `PlayerEffects.IsItemUsable(type)` |
| [1] HP 低於 60% 綠光 | `PlayerHealth.CurrentHp / MaxHp`、`OnHpChanged`（60% 放 HotbarUI 的 Inspector）|
| [2] 附近有煙霧區時微亮 | 🆕A26 `PlayerEffects.NearbySmokeZoneCount > 0`（= `ClearableSmoke.CountInRadius(玩家位置, GumClearRadius)`）（DECISIONS 3.0-D1：看煙霧區）|
| [3] ∞、冷卻轉圈 | `PlayerEffects.SprayCooldownRemaining / SprayCooldown` |
| 用完變灰打叉 | 數量 0 |
| 閃光 | DynamicHintUI 依 `FlashSlot` 通知（C 內部） |
- 按 1／2／3：**C 的 Inventory 監聽 `PlayerEffects.OnItemHotkeyPressed`**（第 12 節），數量 > 0 時選中那一格並呼叫 `TryUseSelected()`（和右鍵同一個函式），HotbarUI 只負責顯示。⚠️ A26 已完成，**C 接上前數字鍵沒有效果**。

### 🆕3.0 NPC 頭上圖示 `NpcStatusIcon`（C，C24）
- C 做 Prefab＋元件；**B 掛到三位求救 NPC**，故事流程中呼叫 `void SetState(NpcIconState state)`（求救 → `NeedsHelp`；交付前 → `HasReward`；其他 → `None`）。
- 畫面提示文字（「附近似乎有人需要幫助。按下 E 與 ○○ 對話。」「○○ 似乎有東西想交給你」）由 B 的步驟用 `TaskHint.SetTask("StoryEvent", …)` 設定，文字在故事資料。
- 吸菸 NPC 的「[E] 連打熄菸」：C 監聽 `BossHintDirector.OnNearbySmokerChanged`，畫在那位 NPC 頭上。

### 🆕3.0 命中飄字與傷害數字（C，C26）
- 「淨化 +4%」：`GameManager.OnPurificationAdded(units, Monster)` → 顯示 `units / 10`％（1 秒淡出）。
- BOSS 傷害數字：`BossHealth.OnBossDamaged(amount, source)`，位置 `BossHealth.DamageNumberPoint`（0.8 秒淡出）。

### 已存在、3.0 改變的 C 類別
| 類別 | 3.0 |
|---|---|
| `RulesIntroWindow` | ✅ **A21 已刪除**（A27 起不會再收到事件） |
| `BossHealthBar` | 改聽 `OnPhaseChanged(Phase3)` 顯示（不要聽 `OnRulesIntroRequested`）|
| `C2OpeningDialog` | 改用 ChoiceUI；✅ **A21 已刪除** |
| `HelpPromptUI` | 故事改用 ChoiceUI 後不再使用；✅ **A21 已刪除** |
| `Inventory` | 🆕3.0 監聽 `PlayerEffects.OnItemHotkeyPressed`；✅`SetCount(ItemType, int)`（A19 重新挑戰時由 A 呼叫） |
| `HUD` | 任務名稱（例：《我們不是朋友嗎？》）：B 用 `TaskHint.SetTask("StoryEvent", …)`，HUD 不用改 |

---

## 30. 🆕3.0 環境對話與 B 的類別（擁有者：B；🆕 `Scripts/Ambient/`）

> B 的類別 A **不建空殼**，由 B 的任務建立；名稱、參數照這節寫。

### 🆕3.0 環境對話（B：B25 程式、B26 配置；C：C27 氣泡與 85 句資料；🆕3.0 `Scripts/Ambient/`）【待 B、C 確認】
- `AmbientDialogue`（B，每位 NPC）、`AmbientDialogueManager`（B，全場一個）、`AmbientDialogueDatabase`（ScriptableObject，**類別 B 寫、資料內容 C 填**）。
- **C27 要等 B25 的資料類別合併後才能建資料檔** → 建議 B25 第一個 commit 先交資料類別。
- 每句台詞的欄位（GDD 9.6）：`string Id`、`string Text`、`AmbientCategory Category`（A 吸菸碎念／B 二手菸反應／C 彩蛋／D 遊戲提示／E 衛教）、`AmbientNpcType[] AllowedNpcTypes`（Smoker／Passerby／Quitter／Hint）、`GamePhase MinPhase`、`GamePhase MaxPhase`、`AmbientQuestRequirement Quest`（Any／StoryNotStarted／AnyStoryUnfinished／StoryCompleted）＋`int StoryIndex`、`AmbientItemRequirement Item`（None／Any／Specific）＋`ItemType RequiredItem`、`float Weight = 1`、`bool IsEnabled`。（enum 由 B 定義在 Ambient 資料夾）
- B25 讀的資料：
| 需要 | 讀哪裡 |
|---|---|
| 目前階段 | `PhaseManager.CurrentPhase`、`OnPhaseChanged` |
| 能不能顯示 | `GameManager.IsInterrupted`、`OnInterruptChanged`、`State`（Paused、Ended 不顯示）|
| 各故事狀態 | `PhaseManager.GetStoryState(i)`、`OnStoryStateChanged` |
| 持有道具 | `Inventory.GetCount(type) > 0`（C）|
- 氣泡 Prefab（C27）：🆕3.0 `AmbientDialogueBubble`（C）：`void Show(string text, float displaySeconds, Action onHidden)`、`void Hide()`（淡入 0.2、淡出 0.3，數值在 B 的 Inspector 傳進來）。

### B 的類別
| 類別 | 3.0 |
|---|---|
| 🆕3.0 `PrologueSequence`（B18，`Scripts/Opening/`） | 第 24 節 |
| `OpeningSequence`（B19） | 接受路線：第一幕的三位路人隨機一位；拒絕路線：煙化成菸怪＋字幕 |
| `StoryEventDirector`、`StoryEventData`、`StoryTeleporter`（B20–B23） | 第 25 節；**不做 NpcFollowGuide**（DECISIONS 3.0-R3）|
| `SmokeMonster`（B24、B27） | 🆕3.0 `Group`；拒絕時「打不動」；監聽 `PlayerAttack.OnHitResolved` 做閃白 0.1 秒、擊退 0.5 公尺、粒子 |
| `SmokeMonsterSpawner` | 移除故事一、二的菸怪；🆕I5 故事三的菸怪也取消（3.0-D33）；空檔清完呼叫 `NotifyEventGapMonstersCleared()`（不算 Refusal） |
| `BossVisualFeedback` | 自己跳的「降落了／飛到空中」Toast **改由 BossHintDirector 負責** → ✅ A21 已刪除（A 代改；只保留地面投影光圈）|
| `SimpleStoryNPC`、`StoryLocationController` | 舊版 `Input.GetKeyDown(E)` 違反規則 → B20 改成 `IInteractable` |

---

## 31. 🆕3.0 三條流程（誰呼叫誰）

### a. 序章 → 選擇 → 接受／拒絕
```
[B] PrologueSequence.Start
    ├ RouteManager.HasSeenPrologue == true → 直接跳到「選擇」
    └ false → SetInterrupted("Prologue")、SetControlLock("Prologue")、只留 Look
        → NarrationUI.Show(序章旁白, FullScreen) → 第一幕 DialogueUI.Show(朋友台詞)
        → RouteManager.MarkPrologueSeen()
選擇：[C] ChoiceUI.Show("", ["接受", "拒絕"], i =>) → [A] RouteManager.ChooseRoute(route) ⇒ OnRouteChosen（B 聽）
├ 接受：[B] OpeningSequence 玩家點菸 → 第一幕路人隨機一位 → 咳嗽 → 台詞 → 動手 → 暈倒
│        → RouteManager.NotifyOpeningFinished() → [A] 重新載入 GameScene
│        → 新場景 HasSeenPrologue == true → 直接回到選擇
└ 拒絕：[B] 玩家台詞 → 朋友點菸 → 煙化成教學菸怪 → 畫面變灰 → NarrationUI(字幕, Subtitle)
         → 車庫門開好 → 放開 "Prologue" → RouteManager.NotifyOpeningFinished()
         ⇒ OnOpeningFinished(RefuseSmoke) → [A] PhaseManager.BeginTutorialPhase() → 新手教學（不變）
「重新開始」：GameManager.RestartToOpening() → 重新載入（HasSeenPrologue 還是 true）→ 直接回到選擇
「返回主選單」：GameManager.ReturnToMainMenu() → ClearPrologueSeen() → 下次開始重播序章
```

### b. 一段故事（含故事二、三的拒絕與重新接受）
```
[A] ⇒ OnStoryEventRequested(n)                          （第一階段結束、或空檔結束／清完提前）
[B] Director 執行 StoryEventData[n].Steps：
    RewardTalk：NPC 跑來、NpcStatusIcon.SetState(NeedsHelp)、TaskHint「附近似乎有人需要幫助…」→ 等玩家按 E
    Dialogue（求救）→ Choice
      ├ Accept → [A] ReportEventAccepted(n)
      └ Refuse（n = 1、2）→ [A] ReportHelpRefused(n)
          [A] SmokeSource.SetRefusalState(true) ⇒ OnRefusalStateChanged(true)（B 打不掉外觀）
              ⇒ OnHelpRefusedChanged(true)（B：NPC 跟隨、清掉任務提示）
              ⇒ OnRefusalNpcLine(n, 台詞) → [B] NPC 說話 → NotifyRefusalNpcLineFinished() → [A] Toast 警告
              暴露值全城每秒 +2；RefusalMonsterSpawner 每 3 秒淡入 1 隻（Group = Refusal，最多 15）
              （中斷時以上都停）
          [B] 玩家對 NPC 按 E → 重跑同一個 Choice
              ├ 再拒絕 → ReportHelpRefused(n)（不重新計算，台詞與警告再一次）
              └ 幫忙 → ReportEventAccepted(n)
                  [A] SetRefusalState(false) ⇒ OnHelpRefusedChanged(false)；補生成菸怪淡出刪除、不計進度
    → Teleport（StoryTeleporter，"Teleport" 中斷）→ MiniGame（MiniGameHost，"MiniGame" 中斷）
    → Dialogue … → Interact（按 E）→ MedicalRecord（只有故事二）／VolumeMiniGame（只有故事三，空白鍵）
    → SceneAction（結局：吸菸者走向吸菸室／巷口）
    → RewardTalk：NpcStatusIcon.SetState(HasReward)、TaskHint「○○似乎有東西想交給你」→ 按 E → Dialogue
    → GiveItem：[A] ItemRewards.Grant(道具, onClosed) ⇒ OnItemGranted（C 背包）⇒ OnItemPresentRequested（C 道具取得畫面，"ItemAcquired" 中斷）→ 玩家點擊 → onClosed
    → ReturnToStreet：傳送 → [A] ReportEventCompleted(n)
[A] PhaseManager：AddPurification(100, StoryCompleted) ⇒ OnPurificationAdded、OnProgressChanged
    ⇒ OnStoryStateChanged(n, Completed)（環境對話重篩）
    ├ n = 0、1 → 空檔 20 秒 ⇒ OnEventGapStarted(n)（B 生成 2 隻 EventGap 菸怪）
    │   ├ 2 隻都打倒 → [B] NotifyEventGapMonstersCleared() → 提前結束
    │   └ 20 秒到（中斷時不倒數）
    │   ⇒ OnEventGapEnded(n) ⇒ OnStoryEventRequested(n + 1)
    └ n = 2 → 藏寶圖 ⇒ OnTreasureMapObtained；TaskHint「到吸菸室裡看看吧！」
```

### c. 寶箱 → BOSS 登場 → 快捷欄 → 開戰 → 動態提示
```
[A] 玩家對 TreasureChest 按 E
    ├ 淨化 < 600 → Toast「路上好像還有還沒消除的煙怪」⇒ OnChestLocked
    └ ≥ 600 → ⇒ OnChestOpened（B 開箱動畫）
        → ItemRewards.Grant(NicotineSpray, onClosed) ⇒ C 道具取得畫面 → 玩家點擊關掉
          （C19 還沒接上：印「（道具取得畫面 C19 尚未接上，已跳過）」直接往下）
        → PhaseManager.EnterPhase3()（✅A27：畫面關掉之前不會進入第三階段）
[A] 淨化鎖 60% → 快照（第一次）→ 吸菸 NPC 出現 ⇒ OnPhaseChanged(Phase3)（🆕3.0 C 血條顯示）
    → BossController.BeginIntro() ⇒ OnBossIntroRequested
[B] 登場動畫（"Cutscene"）：衝出吸菸室、吸菸者散開 → NotifyBossIntroFinished()
    （沒有人監聽時 A 印「（BOSS 登場動畫 B16 尚未接上，已跳過）」直接往下）
    🆕A27 重新挑戰時：⇒ OnBossIntroSkipHintChanged(true)（C 右下角「按左鍵跳過」）
        └ 玩家按左鍵 ⇒ OnBossIntroSkipped（B 立刻結束動畫）⇒ OnBossIntroSkipHintChanged(false)
[A] （🆕3.0 不再有規則視窗）⇒ OnBossFightStarted（每場只一次）
    ├ [C] HotbarUI 從下方滑入
    ├ [A] BossController.StartFight()（先在天上）、SmokerNPC 開始抽菸
    └ [A] BossHintDirector 開始：1 秒後 ⇒ OnHintRequested(BattleStart) → [C] DynamicHintUI 頂端橫幅＋快捷欄閃光
戰鬥中：
    BossController ⇒ OnStateChanged(Ground)（第一次）→ ⇒ OnHintRequested(BossLanded)
    PlayerHealth ⇒ OnDamaged(SmokeRing) → HitBySmokeRing（每場 1 次）；HitFeedback 震動（🆕A28 不閃紅）⇒ OnPlayerHitFeedback（C HP 條震動）
    BossHealth ⇒ OnBossDamaged 且還有人抽菸 → AttackWhileSmoking（每場最多 3 次，冷卻 5 秒）；C26 傷害數字
    煙霧區 ≥ 3（15 公尺內）且有口嚼錠 → SmokeZonesDense（1 次，[2] 閃光）
    HP < 50% 且有貼片 → LowHp（1 次，[1] 閃光）
    靠近抽菸 NPC 2 公尺 ⇒ OnNearbySmokerChanged(npc) → C24 頭上「[E] 連打熄菸」→ QTE（8 下）
    最後一位熄滅 ⇒ SmokerNPC.OnAnySnuffed（抽菸人數 0）→ AllSnuffed（中央紅字）；同一幀 BossController ⇒ OnStateChanged(Final)
    按 1／2／3 ⇒ PlayerEffects.OnItemHotkeyPressed → [C] Inventory → TryUseItem → 回傳 Consumed 才減 1
（打倒 BOSS → 結局 → 結算：不變）
重新挑戰：重新載入 → 重播登場（可按左鍵跳過，DECISIONS 3.0-D17）→ 提示紀錄清空 → 所有提示重播（DECISIONS 3.0-D12）
```

---

## 32. 🆕3.0 數值清單（新增或改變）

| 數值 | 預設 | 放在 |
|---|---|---|
| 一段故事完成的淨化 | 100 | PhaseManager `_storyCompletedUnits` |
| 菸怪淨化：教學／第一階段／空檔／故事／拒絕補生成 | 0／40／25／0／0 | 🆕A24 GameManager（類別制） |
| 空檔秒數 | 20 | PhaseManager 🆕A24 `_storyGapSeconds`（舊名 `_eventGapSeconds`） |
| 總和檢查用：故事三菸怪數／每段空檔菸怪數 | 3／2（I5 起故事三沒有菸怪，故事菸怪每隻 0 點，不影響總和；A20 可改 0） | PhaseManager `_storyMonsterCount`／`_gapMonstersPerGap` |
| 拒絕：全城每秒上升 | 2 | ExposureSystem（不變） |
| 拒絕：間隔／上限／距離／淡入淡出 | 3 秒／15／2–10 公尺／0.8 秒 | RefusalMonsterSpawner（不變） |
| QTE：時間／次數／距離／角度 | 2／**8**／2／90 | SmokerNPC |
| 頓幀：秒數／時間倍率 | 0.05／0.05【暫定】 | HitFeedback `_hitStopSeconds`／`_hitStopTimeScale` |
| 命中菸怪震動：秒數／幅度 | 0.1／0.05 公尺【暫定】 | HitFeedback `_hitShakeSeconds`／`_hitShakeAmplitude` |
| 玩家受擊：震動秒數／幅度（🆕A28 不閃紅） | 0.2／0.15 公尺【暫定，比命中大】 | HitFeedback `_hurtShakeSeconds`／`_hurtShakeAmplitude` |
| 🆕A28 目標閃白：秒數／自發光強度 | 0.1／2 | HitReaction `_flashSeconds`／`_flashEmissionIntensity` |
| 🆕A28 菸怪後退：距離／秒數 | 0.3 公尺／0.1 | HitReaction `_monsterKnockbackDistance`／`_monsterKnockbackSeconds`（取代 B27 的 0.5 公尺） |
| 🆕A28 BOSS 後退：距離／秒數 | 0.3 公尺／0.1 | HitReaction `_bossKnockbackDistance`／`_bossKnockbackSeconds` |
| 🆕A28 BOSS 天上飛行：速度／離玩家半徑／最短目標距離／換目標秒數／發射前轉向 | 4 公尺／秒、25 公尺、5 公尺、8 秒、0.8 秒【暫定】 | BossController `_skyMoveSpeed`／`_skyTargetRadiusAroundPlayer`／`_skyTargetMinDistance`／`_skyRetargetSeconds`／`_faceBeforeFireSeconds` |
| 🆕A28 BOSS 降落前飛回原點的速度 | 8 公尺／秒【暫定】 | BossController `_returnSpeed` |
| 🆕A28 BOSS 移動範圍：往內縮／找不到牆的半徑／障礙物忽略高度 | 5 公尺、12 公尺、1 公尺 | BossController `_moveAreaMargin`／`_fallbackAreaRadius`／`_obstacleIgnoreBelow` |
| 🆕A28 天上菸圈間隔（地面不變 2.6） | 4 秒【暫定】 | BossAttack `_skyRingInterval` |
| 飄字淡出／傷害數字淡出 | 1／0.8 秒 | C26 的 UI |
| 鏡頭震動強度、音量 | 1、1 | GameSettings（玩家設定）|
| 開戰橫幅延遲 | 1 秒 | BossHintDirector |
| 提示次數 | 攻擊時還有人抽菸：每場 3 次；其他每場 1 次（🆕A29，3.0-D29） | BossHintDirector `_rules` |
| 提示冷卻（攻擊、被擊中） | 5 秒（被擊中只有 1 次，冷卻用不到） | BossHintDirector `_rules` |
| 煙霧區密集：半徑／數量 | 15 公尺／3 個 | BossHintDirector |
| 低血量提示 | 50% | BossHintDirector |
| 靠近吸菸 NPC 提示距離 | 2 公尺（讀 SmokerNPC 的互動距離） | BossHintDirector |
| 快捷欄 [1] 綠光門檻 | 60% | HotbarUI（C） |
| 提示顯示秒數（橫幅 2、氣泡 3、短提示 2） | 見 GDD 8.3 | DynamicHintData（C） |
| 環境對話：觸發／離開半徑、延遲、顯示、淡入淡出、冷卻、上限、重複排除、渲染距離 | 3／4 公尺、0.2–0.6、4、0.2／0.3、15–30、3、2、8 公尺 | AmbientDialogue／Manager（B） |
| 環境對話類型權重 | GDD 9.3 表 | AmbientDialogueManager（B） |
| 塗色完成門檻 | 80% | Coloring 設定（C） |
| BOSS（8.7） | 沿用 2.x 的值（菸炮已取消） | 不變 |

---

## 33. 🆕ANI01–04 玩家動畫（擁有者：A；`Scripts/Player/`）

> 交接與操作細節：`docs/integration/ANI01-04_PlayerAnimation.md`。規則：DECISIONS 3.0-D44。
> 兩個元件都掛在 `Player.prefab` 根物件（選單 `Tools/Smokee/A - ANI 4…` 已加好）。**找不到 Animator（玩家還是膠囊）時什麼都不做**，ART01 放入模型後自動生效。

### `PlayerAnimationDriver` `Scripts/Player/PlayerAnimationDriver.cs`
只讀取其他系統的狀態與事件，設定 Animator 參數；**不改任何遊戲數值與判定時間**。

| 成員 | 說明 |
|---|---|
| `bool IsReady { get; }` | 有 Animator 與 Controller（= 有正式模型） |
| `static bool TryPlayFaint(Transform player)` | 【給 B 的 OpeningSequence】播暈倒動畫並讓香菸掉落。回傳 true = 已播動畫，**呼叫方不要再旋轉玩家物件**；false = 沒有模型，照原本方式演出 |
| `bool PlayFaint()` | 同上（實體方法） |

| 觸發來源（只聽，不改） | 動作 |
|---|---|
| `PlayerController.OnJumped`、`HorizontalVelocity`、`IsGrounded` | 走跑跳 |
| `PlayerAttack.OnAttack` | 揮拳（判定仍在按下那一幀） |
| `PlayerEffects.OnSprayFired` | 噴霧 |
| `ExposureSystem.IsMaxed`（`GameManager.IsInterrupted` 時不咳） | 咳嗽，每 4 秒 |
| `RouteManager.OnRouteChosen(AcceptSmoke)` | 右手出現香菸、吸菸 |
| `PlayerInteractor.OnQteModeChanged` | QTE 期間捏熄 |
| `StoryLocationController.OnPlayerSnuff` | 故事一捏熄 1.1 秒 |
| `PhaseManager.CurrentPhase == Phase3` 且 `Inventory.Instance.SelectedItem`（C，只讀） | 左手拿選到的道具 |
| `PlayerController.IsFirstPerson` | 第一人稱時隱藏手上道具 |

### `PlayerHandProps` `Scripts/Player/PlayerHandProps.cs`
| 成員 | 說明 |
|---|---|
| `bool IsReady` / `ItemType? HeldItem` / `bool IsCigaretteVisible` / `Transform SprayMuzzle` | 狀態（只讀） |
| `void SetHeldItem(ItemType? item)` | 手上拿哪個道具（null = 空手）。**只給 PlayerAnimationDriver** |
| `void SetCigaretteVisible(bool visible)` | 右手香菸顯示／隱藏 |
| `void SetHiddenByView(bool hidden)` | 第一人稱時全部隱藏 |
| `void DropCigarette()` | 香菸掉到地上變菸蒂（用 `HeldCigarette.Drop()`） |

### `StoryLocationController`（擁有者：B；🆕ANI04 A 代改）
| 成員 | 說明 |
|---|---|
| 🆕 `static event Action<Transform> OnPlayerSnuff` | 參數：吸菸者。故事一玩家捏熄的那一刻 ⇒ 玩家捏熄動作（只有外觀） |
| 🆕 `PlaySceneAction("PlayerSnuff")` | 停煙、`HeldCigarette.DropAllUnder(smokerNPC)`、發出 `OnPlayerSnuff`、鎖玩家 1.2 秒後解鎖；**吸菸者不走開**。其他 actionId 照舊（走開） |

### B 的 `OpeningSequence`（🆕ANI03 A 代改）
接受路線兩個玩家倒地的地方先呼叫 `PlayerAnimationDriver.TryPlayFaint(player)`；回傳 true 時不再旋轉、移動玩家物件（路人的手部演出不變）。

---

## 34. 🆕V05／V07／V11／V12／V13／V14 淨化特效（擁有者：A；`Scripts/Combat/`、`Scripts/Core/TutorialGlow.cs`、`Scripts/Player/HealEdgeGlow.cs`；資產在 `Assets/_Project/VFX/Purify/`）

整體風格：白色光為主，帶一點淡綠、淡青（代表「淨化」，和灰色菸怪對比）。全部用一般遊戲時間（Esc 暫停時停住、A28 頓幀時跟著變慢），鏡頭震動設 0 不影響。**暫停、中斷狀態、結算時不播放新的特效**（DECISIONS 3.0-D45～D50）。

| 特效 | Prefab | 什麼時候 | 播在哪裡 |
|---|---|---|---|
| V05 命中 | `FX_PurifyHit` | `PlayerAttack.OnHitResolved`；`Blocked`（打不動）不播；揮空沒有事件 | 命中點。菸怪 1 倍、近戰打中 BOSS 1.5 倍、噴霧打中 BOSS 1 倍 |
| V11 噴霧 | `FX_SprayMist` | `PlayerEffects.OnSprayFired`（冷卻中不觸發） | 第三人稱：噴霧瓶口 `PlayerHandProps.SprayMuzzle`；第一人稱：鏡頭右下前方 0.8 公尺、0.6 倍。朝噴霧終點 |
| V12 貼片 | `FX_PatchHeal` ＋ `HealEdgeGlow` | `PlayerEffects.OnItemUsed(NicotinePatch)`（只有真的用掉） | 玩家腳底（跟著玩家）＋畫面邊緣淡綠光 0.5 秒淡出 |
| V07 教學發光 | `FX_TutorialGlow`（在 `TutorialMarker.prefab` 底下） | TutorialManager 開關標記時 | 第 2 步發光位置（直徑 3 公尺）；第 3 步菸怪附近（直徑 6 公尺）；第 4 步貼著菸怪（0.5 倍）。不改目標物件的材質 |
| 🆕V13 口嚼錠光環 | `FX_GumClearRing` | `PlayerEffects.OnGumUsed`（只有真的用掉：數量 0、第三階段前不觸發）。附近沒有煙霧區也照常播（道具照樣消耗） | 玩家腳下的地面（往下找地面）。淡青光環 0.5 秒【可調】擴散到 `OnGumUsed` 傳來的**實際清除半徑**（15 公尺）後淡出 |
| 🆕V13 煙霧區光點 | `FX_GumClearPuff` | 同一次口嚼錠清掉的每個煙霧區（`ClearableSmoke.OnSmokeCleared`） | 煙霧區中心往上 0.4 公尺，白色小光點散開往上飄（約 0.9 秒）。範圍外的煙霧區沒有 |
| 🆕V14 捏熄菸蒂 | `FX_SnuffSpark` | 故事一 `StoryLocationController.OnPlayerSnuff`；第三階段 `SmokerNPC.OnAnySnuffed`（QTE 成功）。兩個都可在 Inspector 關掉 | 那位吸菸者手上香菸的菸頭（`HeldCigarette.OnAnyDropped` 的 `SmokePoint`）；找不到香菸時用吸菸者身上的備用位置。暖橘小火星＋一縷細白煙，約 0.6 秒 |

### `PurifyFx` `Scripts/Combat/PurifyFx.cs`（掛在每個特效 Prefab 根物件）
| 成員 | 說明 |
|---|---|
| `void Play(float scale = 1f)` | 從頭播一次；scale = 這次的大小倍率 |
| 🆕V13 `void Play(float scale, float timeScale)` | 同上，另外指定時間倍率（粒子存活與發射時間一起乘上；2 = 慢一倍） |
| `void StopLoop()` | 循環特效停止產生新粒子，剩下的淡出 |
| `void StopImmediately()` | 立刻清掉 |
| `bool IsPlaying` / `bool IsLooping` | |
| `event Action<PurifyFx> OnFinished` | 播完；**有人監聽時不會自動刪除**（物件池用） |
| `void ApplySettings(float scale = 1f)` | 把 Inspector 的大小、數量、持續時間、亮度、染色套用到粒子（Play 會自動呼叫） |
- Inspector 可調：`_sizeMultiplier`、`_countMultiplier`、`_durationMultiplier`、`_alphaMultiplier`、`_tint`。**不要直接改子物件的粒子設定**（會被蓋掉）。
- 共用顏色 `PurifyFxPalette`（`VFX/Purify/PurifyFxPalette.asset`）：Core 白、Mint 淡薄荷綠、Cyan 淡青、Mist 霧白、EdgeGlow 邊緣綠、🆕V14 Ember 火星暖橘（`PurifyColorRole.Ember`）。共用材質 `M_PurifyAdditive`（發光）、`M_PurifyAlpha`（霧）、`M_PurifyRingAdditive`（光圈），URP Particles/Unlit。

### `PurifyFxSpawner` `Scripts/Combat/PurifyFxSpawner.cs`（掛在 Player 上）
| 成員 | 說明 |
|---|---|
| `PurifyFx Spawn(PurifyFx prefab, Vector3 position, Quaternion rotation, float scale)` | 從物件池取出並播放（每種最多 12 個，超過重複使用最早的） |
| 🆕V13 `PurifyFx Spawn(PurifyFx prefab, Vector3 position, Quaternion rotation, float scale, float timeScale)` | 同上，另外指定時間倍率 |
| `static bool CanPlayNewEffects()` | 遊戲進行中、沒有暫停、沒有中斷才是 true |
| `int PooledObjectCount` | 物件池裡的物件數（測試用） |
- 特效物件放在場景最上層的 `PurifyFxPool` 物件底下（不受玩家縮放影響）。
- 🆕V13／V14 Inspector：`_gumRingExpandSeconds`（擴散秒數 0.5）、`_gumRingRadiusScale`（光環半徑 ÷ 清除半徑，1）、`_gumPuffScale`、`_gumPuffHeight`；`_snuffScale`、`_snuffInStory`、`_snuffInPhase3`、`_snuffFallbackOffset`。
- 🆕V13／V14 只聽事件，**不改道具效果、不改捏熄流程**。同一幀收到的「煙霧區被清掉」「香菸開始掉落」先記下來，口嚼錠／捏熄通知來時使用，`LateUpdate` 清空（走開、暈倒造成的掉落不會播 V14）。

### `HealEdgeGlow` `Scripts/Player/HealEdgeGlow.cs`（掛在 Player 上）
- `void Play()`、`void StopImmediately()`。執行時自己建一張全螢幕 Canvas（sortingOrder 100，在所有 HUD、提示 UI 下面）。**不用 URP 暗角**（暗角是 B 的 V06 `ExposureScreenEffect` 在用），所以和受傷閃紅可以同時出現、不會互相蓋掉。

### `TutorialGlow` `Scripts/Core/TutorialGlow.cs`（掛在 `TutorialMarker.prefab` 根物件）
- 沒有公開成員。監聽 `TutorialManager.OnStepChanged` 調整大小，往下找地面讓光圈貼地。

### 選單（A 的 Editor）
- `Tools/Smokee/A - V 淨化特效：建立全部（V05 V07 V11 V12）`：產生貼圖、材質、顏色設定與 4 個 Prefab（**重按會重設 Prefab 上調過的數值**）
- 🆕`Tools/Smokee/A - V 淨化特效：建立 V13 V14（口嚼錠、捏熄）`：只產生 V13、V14 的 3 個 Prefab（不會重設 V05～V12）
- `Tools/Smokee/A - V 淨化特效：掛到 Player 與教學標記`：Player.prefab 加 `PurifyFxSpawner`、`HealEdgeGlow`（🆕並填好 V13、V14 的 Prefab）；TutorialMarker.prefab 關掉黃色圓柱、加 V07
- `Tools/Smokee/A - V 淨化特效：截圖全部`：截圖存到專案根目錄 `VfxCaptures/`（不提交）；🆕`截圖 V13 V14` 只截這兩個

### 和 B、C 的特效同時出現
- 打中菸怪：B27 灰白煙霧（`HitVfxSpawner`）＋ A 閃白後退 ＋ V05 白綠小閃光（0.3 秒內消失）。打倒時 V04 消散特效 ＋ C26「淨化 +4%」。
- 打中 BOSS：B27 煙霧（噴霧命中時 B 另加淡綠光點）＋ V05 ＋ C26 傷害數字。
- 貼片＋受傷：V06 暗角變紅（B）＋ V12 邊緣綠光（A 的 UI），兩者分開畫。
- 🆕口嚼錠：B 的 `ItemVfxFeedback` 口嚼錠波紋（綠色圓柱）和 V13 是同一個效果，✅**已刪除**（2026-12-16 A 決定並代改，DECISIONS 3.0-D52），只保留提示文字。B 的煙霧區外觀（`SmokeZoneVisual`）被清掉時沒有自己的消失特效，V13 光點不會和它重複。
- 🆕捏熄：B 的 V01 `CigaretteAndExhaleVfx`（✅2026-12-16 A 代改）也聽 `HeldCigarette.OnAnyDropped`：香菸一掉落就熄滅、**不冒熄滅白煙**，熄滅的火星與細煙只有 V14；平常火星、細煙跟著 `HeldCigarette.TipPosition`，吐煙從 Humanoid 頭部前方（見 DECISIONS 3.0-D53）。

## 35. 🆕NPC 動畫（ANI05、ANI07–09；擁有者：A；`Scripts/Interaction/NpcAnimationDriver.cs`、`ThrownProp.cs`）

> 交接細節見 `docs/integration/ANI07-09_NpcAttack.md`。Controller：`Assets/_Project/Models/Animations/NPC/NpcAnimator.controller`（選單 `Tools/Smokee/A - ANI07-09 2` 或 `A - ANI05 2` 重建，兩個一樣）。
> 掛在 NPC 根物件，模型（Humanoid Animator）放在底下任何一層。**Root Motion 關閉，NPC 的位置一律由程式移動**；走、跑由 driver 量根物件速度自動切換。找不到 Animator／Avatar／Controller 時所有方法都不會出錯（回呼會立刻被呼叫）。

### a. ANI05（吸菸、遞菸、通用欄位）
| 成員 | 說明 |
|---|---|
| `void StartSmoking()`／`StopSmoking(CigaretteEnd end)` | 拿著菸待機＋每 4～8 秒吸一口；停止時香菸 `Drop`／`Hide`／`Keep` |
| `void OfferCigarette(Transform target)`／`EndOffer(bool keepSmoking)` | 遞菸，伸出去後停住直到收回 |
| `void PlayAction(AnimationClip clip, bool loop, Action onFinished = null)`／`StopAction()` | 給 B 的 ANI06：上半身播任意片段（片段放 B 自己的資料夾） |
| `event Action<NpcAnimationDriver> OnExhale` | 吸一口播完、吐煙的那一刻 |
| `bool IsReady`、`IsSmoking`、`IsOffering`、`HasCigarette`；`Transform CigaretteTip`、`MouthPoint` | 狀態與位置 |

### b. 🆕ANI07–09（開場路人動手）
| 成員 | 說明 |
|---|---|
| `bool SwingCane(Transform target, Action onHit = null, Action onFinished = null)` | ANI07 老奶奶揮拐杖。`onHit` = 揮到命中的那一刻 |
| `bool ThrowLollipop(Transform target, Action onHit = null, Action onFinished = null)` | ANI08 小朋友丟棒棒糖。放手時複製一支沿拋物線飛向 target，`onHit` = 棒棒糖打到 target 的那一刻；之後彈開落地、停留後消失 |
| `bool SwingHanger(Transform target, Action onHit = null, Action onFinished = null)` | ANI09 媽媽揮衣架 |
| `bool PlayAttack(Transform target, Action onHit = null, Action onFinished = null)` | 依 `AttackKind` 自動選上面其中一個 |
| `static bool TryPlayAttack(Transform npc, Transform target, Action onHit, Action onFinished = null)` | **給 B 的開場用**：npc 能動手 → 播並回傳 true；否則 false、什麼都不做（請用原本的演出） |
| `static float GetAttackDistance(Transform npc, float fallback)` | 能動手時回傳建議停下的距離（拐杖 1.1、棒棒糖 3、衣架 1.0 公尺），否則 fallback |
| `event Action<NpcAnimationDriver, NpcAttackMoment> OnAttackMoment` | `Impact`（拐杖、衣架命中）、`Release`（棒棒糖放手）、`ProjectileHit`（棒棒糖打到）、`Finished`（播完）。**B 的音效、特效請接這個事件** |
| `NpcAttackKind AttackKind`（`None`／`Cane`／`Lollipop`／`Hanger`）、`bool CanAttack`、`IsAttacking`、`float AttackDistance`、`Transform AttackProp` | 狀態 |
| `void SetAttackProp(Transform prop, NpcAttackKind kind = None)`、`ResetAttackProp()` | 換道具／道具拿回手上並清掉場上的棒棒糖 |
| `static bool ComputeRightGrip(Animator, out Vector3, out Quaternion)` | 右手握把位置（相對手骨）：+Y 朝大拇指側、+Z 朝手指 |

- **道具綁手**：Inspector `_attackProp` 留空時，自動找根物件底下名稱以 **`AttackProp_`** 開頭的物件（GameScene 開場三位路人的 `AttackProp_Item_Cane／Lollipop／Hanger` 就是），移到右手骨頭下的 `AttackSocket_R`。動手方式依名稱含 `Cane／Lollipop／Hanger` 判斷，也可在 Inspector `_attackKind` 指定。每種道具的位置角度在 Inspector「Cane／Lollipop／Hanger → Prop Position／Prop Euler」調整。
- **關鍵時間點**：driver 讀上半身層動畫播放進度（0～1），到 Inspector 的 `Key Time` 時發事件（**不用 Animation Event**，和 ANI05 吐煙同一種做法）。
- **命中鏡頭震動**：命中時 driver 自己呼叫 `CameraShake.Shake(0.15, 0.05)`【可調，Inspector「命中時的鏡頭震動」，0 = 不震】，B 不用再震。
- Animator 參數（B 不用直接設）：`Attack`（Trigger）、`AttackType`（Int：1 拐杖／2 棒棒糖／3 衣架）、`AttackSpeed`（Float）；上半身層狀態 `SwingCane`、`ThrowLollipop`、`SwingHanger`。
- **`ThrownProp`**（A，`Scripts/Interaction/ThrownProp.cs`）：被丟出去的道具，由 driver 自動加上，不用手動掛。`Launch(...)` 參數見程式註解。
- **A 代改 B 的 `OpeningSequence.RouteA_PunchAndRestartRoutine`（2026-12-16，經 A 同意）**：跑向玩家時停在 `GetAttackDistance(...)`；動手時先 `TryPlayAttack(...)`，等 `onHit` 才往下播玩家暈倒；回傳 false 時照舊推 `attackProp`。

## 附錄：2.x（第二次檢核）更新紀錄

> 以下是第二次檢核期間的更新紀錄，保留給查歷史用。

> 更新日期：2026-11-30（A16-1）。依據 `docs/GDD_v3.1.md` 與 `docs/DECISIONS.md`。
>
> **A16-2 更新內容（2026-11-30）**
> - `SmokerNPC` 完成（第 15 節）：第一、二階段藏起來，進入第三階段出現、BOSS 戰開始才抽菸；QTE（離開範圍也算失敗）；🆕 `OnQteProgress`、`OnBeganSmoking`、`IsVisible`、`IsSnuffed`、`StreetPoint`、`Appear()`、`DevSnuff()`
> - 🆕 吸菸 NPC Prefab：`SmokerNPC_○○.prefab`（A）裡巢狀 `SmokerNPCVisual_○○.prefab`（B），4 位各一組
> - BOSS 最終局面完成（第 14 節）：**捏熄最後一位那一下**才進入 Final（場景裡沒有吸菸 NPC 時不會進入）；物理攻擊（降落完成後、水平 3 公尺、預備 0.6 秒、揮下那一刻還在範圍內才打中）；🆕 `BossAttack.IsMeleeWindingUp`、`MeleeCooldownRemaining`、`MeleeRange`
> - 進入 Final 時已經飛出去的菸圈、煙霧區**保留**到自然消失
> - 標 🆕A16 = 這次新增
>
> **A16-1 更新內容（2026-11-30）**
> - BOSS 天上狀態完成（第 14 節）：**開打先在天上**，天上 12 秒 ⇄ 地面 8 秒輪流，起飛／降落各 1.5 秒（狀態在開始移動時就切換）
> - 高度等級：血量每 25% 一級（> 75% 第 0 級…），**回血超過門檻會升回去**；🆕 `SizeScale`、`CurrentHeight`、`TargetHeight`、`IsMovingVertically`、`DevToggleSkyGround()`
> - **外觀縮放改由 B 做**：根物件不縮放；B 依 `OnSizeLevelChanged`／`SizeScale` 縮放 `BossVisual`，A 縮放碰撞體與菸圈發射點（取代「縮放由 A 控制根物件」）
> - 自動回血（每 1 秒結算）：🆕 `BossHealth.RegenPerSecond`
> - 🆕 `BossSmokeZone`（天上的菸圈落到地面留下 3 秒煙霧區）＋ `SmokeZone.prefab`（A）／`SmokeZoneVisual.prefab`（B）；🆕 `BossAttack.OnSmokeZoneSpawned`、`ActiveZoneCount`
> - **刪除** `BossAttack.OnCannonFired`／`OnCannonLanded` 與菸炮 Inspector 欄位；`BossSmokeRing.Launch` 參數改成落地回呼
> - 調整：菸圈存在時間 4 → **10 秒**（地面、天上共用）、噴霧最遠 30 → **50 公尺**、**天上也轉向玩家**；開發用紅色鼻子 `DevNose`（在 A 的 Boss.prefab，B 換正式模型後由 A 刪除）；選單 `A - A16 套用調整`
> - BOSS 在天上時，自己的 7 公尺煙霧用 3D 距離算，**碰不到地面上的玩家**（維持現狀，A 決定）
> - 標 🆕A16 = 這次新增
>
> **A12 更新內容（2026-11-30）**
> - `TutorialManager` 完成（第 5 節）；**第 1 步只能按 V，第 2 步起才能移動、跳躍、奔跑**（取代「跳躍、奔跑全程可用」）
> - 🆕 Inspector `_markerPrefab`（`TutorialMarker.prefab`）、缺少場景物件時的替代方式、`DevCompleteTutorial()`
> - 標 🆕A12 = 這次新增
>
> **A17 更新內容（2026-11-30）**
> - `TreasureChest` 完成（第 13 節）；Prefab 結構：`TreasureChest.prefab`（A）裡巢狀 `TreasureChestVisual.prefab`（B）
> - **沒有人監聽 `OnBossIntroRequested`／`OnRulesIntroRequested` 時自動跳過**（第 4 節，取代 A14 的「停在那一步」）
> - PhaseManager：🆕 `DevPrepareTreasureChest()`；開發者跳到第三階段時背包沒有噴霧會補一個
> - 第三階段快照現在會記下背包的三種道具（第 22 節，讀 C 的 `Inventory.GetCount`）
> - 標 🆕A17 = 這次新增
>
> **A15 更新內容（2026-11-27）**
> - SmokeSource 完成（第 11 節）：🆕 `SetRadiusModifier`／`RemoveRadiusModifier`（key 倍率）、🆕 `OnRadiusChanged`、🆕 `ResetRefusalState`；有 `SmokeMonster` 的物件**自動** `AffectedByRefusal = true`
> - **拒絕幫忙改版（A 決定，2026-11-27）**：煙霧半徑**不擴大**；改成 ① 拒絕期間暴露值**全場景統一每秒 +2** ② 🆕 `RefusalMonsterSpawner` 每 3 秒在玩家 2–10 公尺內補生成菸怪（透明度淡入，接任務後淡出刪除）③ NPC 台詞 → 警告文字。任務提示「煙霧好像越來越濃了……」**刪除**（第 4 節）
> - PhaseManager：🆕 `OnRefusalNpcLine`、🆕 `NotifyRefusalNpcLineFinished()`、🆕 `IsWaitingRefusalLine`、🆕 `DevSetRefusal(bool)`；換場景自動清除拒絕狀態
> - B12 要配合 SmokeMonster 的事項（第 17 節）：B **不用寫計時、不用多呼叫方法**
> - 標 🆕A15 = 這次新增
>
> **A14 更新內容（2026-11-26）**
> - BOSS 地面版完成：`BossController`（狀態機）、`BossHealth`（🆕 `Heal`、實作 `IBossDamageable`）、`BossAttack`（🆕 `ActiveRingCount`、`SmokeRingCooldownRemaining`、`StopAndClearAll`）、🆕 `BossSmokeRing`（第 14 節）
> - **菸炮取消，和菸圈合併成同一種東西**（天上也吐菸圈；天上的菸圈落地留下 3 秒煙霧區，A16）。`OnCannonFired`／`OnCannonLanded` A16 刪除
> - 🆕 BOSS Prefab 結構與擁有者（第 14 節）：`Boss.prefab`／`SmokeRing.prefab`（A）裡面巢狀 `BossVisual.prefab`／`SmokeRingVisual.prefab`（B）
> - PhaseManager：登場 → 規則視窗 → BOSS 戰串接完成；🆕 `DevStartBossFight()`；**沒有人監聽 `OnEndingRequested` 時直接勝利結算**（第 4 節）
> - PlayerHealth 🆕 `DevInvincible`（開發者用，第 9 節）
> - **口嚼錠不能清除菸圈**（只清煙霧區）：`BossSmokeRing` 不實作 `IClearableSmoke`
> - BossController：BOSS 戰中在地面時水平轉向玩家（Inspector `_turnSpeed`，預設每秒 360 度）
> - 刪除：DevTools 的 `FakeBoss`（改用真的 BOSS）
> - 標 🆕A14 = 這次新增
>
> **A13 更新內容（2026-11-25）**
> - 🆕 可選介面 `IInteractCondition`（目標自己的互動條件）、`IQteInteractable`（QTE 期間 E 鍵轉交）；PlayerInteractor 🆕 `CurrentQteTarget`、`OnQteModeChanged`（第 2 節）
> - 🆕 `IBossDamageable`：噴霧只認這個介面（第 1 節）；🆕 `IClearableSmoke` ＋ `ClearableSmoke` 登記表：口嚼錠清除菸圈（第 14 節）
> - PlayerEffects 完成；🆕 `OnItemUseRejected`、`OnGumUsed`、`GumClearRadius`、`IsPhase3ItemAvailable`（第 12 節）
> - 刪除：`PlayerEffects.ApplyItem`／`OnEffectStarted`／`OnEffectEnded`、`ExposureSystem.RiseMultiplier`／`IsVisualSuppressed`、`PlayerAttack.HitCount`、`ItemType` 的 3 個舊道具、`BossAttack.OnSmokeCleared`（改用 `ClearableSmoke.OnCleared`）
> - 標 🆕A13 = 這次新增
>
> **A11 更新內容（2026-11-25）**
> - GameManager：倒數完全移除（時間到不會失敗）；用時；**第三階段淨化進度固定 60%、不跟 BOSS 血量連動**，BOSS 被打倒（🆕 `NotifyBossDefeated()`）才變 100%；結算改用用時
> - PhaseManager：流程完成；🆕 `OnPurificationMilestone`、`NotifyTutorialFinished()`、`BeginTutorialPhase()`、`IsEventInProgress`
> - ScoreCalculator：用時分改成「依秒數比例扣、四捨五入到整數」
> - 🆕 第 22 節「第三階段起點」：`Phase3Checkpoint`、`Phase3Snapshot`（快照）；需要 B、C 配合的介面標「待確認」
> - 刪除：`RoundDuration`、`OnFinalMinute`、`StartRound()`、`DevSetRemainingTime()`、舊版 `ScoreCalculator.Calculate`、`ScoreResult.RemainingSeconds`
> - 標 🆕A11 = 這次新增
