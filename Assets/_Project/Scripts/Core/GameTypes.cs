using System;
using UnityEngine;

/// <summary>
/// 遊戲目前的狀態。
/// </summary>
public enum GameState { Opening, Playing, Paused, Ended }

/// <summary>
/// 開場選擇的路線。路線 A = AcceptSmoke，路線 B = RefuseSmoke。
/// </summary>
public enum OpeningRoute { None, AcceptSmoke, RefuseSmoke }

/// <summary>
/// 菸怪的體型。v3.1 一般遊戲只有小型菸怪（I5 已刪除舊的 Large）。
/// </summary>
public enum MonsterSize
{
    Small
}

/// <summary>
/// 遊戲階段（PhaseManager.CurrentPhase）。
/// </summary>
public enum GamePhase { Opening, Tutorial, Phase1, Phase2, Phase3, Ending }

/// <summary>
/// 新手教學步驟（TutorialManager.CurrentStep）。
/// </summary>
public enum TutorialStep { None, SwitchView, Move, ApproachMonster, Attack, Done }

/// <summary>
/// BOSS 狀態（BossController.State）。
/// Inactive 還沒登場／Intro 登場動畫（3.0 取消規則視窗）／Sky 天上／Ground 地面／
/// Final 菸全部捏熄後永久在地面／Defeated 被打倒。
/// </summary>
public enum BossState { Inactive, Intro, Sky, Ground, Final, Defeated }

/// <summary>
/// 傷害來源（玩家受傷、BOSS 受傷都用），給特效、音效、UI 判斷。
/// </summary>
public enum DamageSource { Exposure, SmokeRing, SmokeCannon, BossMelee, PlayerMelee, Spray, Dev }

/// <summary>
/// 菸怪群組（A24 類別制）：菸怪只標類別，淨化值由 GameManager 依類別決定（GameManager.GetMonsterUnits，Inspector 可調）。
/// Tutorial 0（沒設定類別的菸怪也算這類）、Phase1 40、EventGap 25、StoryEvent 0（3.0 只剩故事三阿公身旁 3 隻）、
/// Refusal 0（3.0 新增：拒絕期間生成的無法消除菸怪）。
/// </summary>
public enum MonsterGroup { Tutorial, Phase1, EventGap, StoryEvent, Refusal }

/// <summary>
/// 可以被個別鎖住的玩家操作（PlayerController.SetActionLocked）。
/// </summary>
public enum PlayerAction { Move, Look, Jump, Run, ViewToggle, Attack, Interact, UseItem }

/// <summary>
/// 衛教道具種類：NicotinePatch（貼片）、NicotineGum（口嚼錠）、NicotineSpray（戒菸噴霧）。
/// 編號寫死、不可改（A13 刪除舊道具時保留原本的編號，避免已存的資料對錯道具）。
/// </summary>
public enum ItemType
{
    /// <summary>尼古丁口嚼錠。</summary>
    NicotineGum = 0,
    /// <summary>尼古丁貼片。</summary>
    NicotinePatch = 1,
    /// <summary>尼古丁戒菸噴霧。（2、4、5 是已刪除的舊道具，不要再用）</summary>
    NicotineSpray = 3
}

/// <summary>
/// 使用道具的結果（PlayerEffects.TryUseItem 回傳）。只有 Consumed 時背包要減 1。
/// </summary>
public enum ItemUseResult
{
    /// <summary>用掉了，背包要減 1（貼片、口嚼錠）。</summary>
    Consumed,
    /// <summary>有效果但不消耗（噴霧）。</summary>
    UsedNotConsumed,
    /// <summary>第三階段前不能用；已自動顯示「此道具將於第三階段使用」（A26），不消耗。</summary>
    NotYet,
    /// <summary>噴霧冷卻中，不消耗。</summary>
    OnCooldown,
    /// <summary>操作被鎖（新手教學、對話中），不消耗。</summary>
    Locked,
    /// <summary>其他原因失敗，不消耗。</summary>
    Failed
}

/// <summary>
/// 一句對話（B 的故事資料、C 的 DialogueUI 共用）。
/// </summary>
[Serializable]
public struct DialogueLine
{
    /// <summary>說話的人，例如「小男孩」；空字串 = 旁白。</summary>
    public string Speaker;
    /// <summary>台詞內容。</summary>
    [TextArea] public string Text;
    /// <summary>（I3）說話者的大頭貼；旁白不顯示。留空時 DialogueUI 顯示灰色方塊代替。</summary>
    public Sprite Portrait;
}

/// <summary>
/// 結算結果，由 ScoreCalculator 產生，ResultUI（C）讀取。
/// </summary>
public struct ScoreResult
{
    /// <summary>是否勝利。</summary>
    public bool IsWin;
    /// <summary>計分用的 HP（勝利：打倒 BOSS 那一刻的 HP；失敗：當下 HP，正常失敗是 0）。</summary>
    public float RemainingHp;
    /// <summary>用時（秒）。v3.1 起代表「用時」，名稱不變。</summary>
    public float ClearTimeSeconds;
    /// <summary>待在煙霧範圍內的總秒數（「吸入二手菸量」）。</summary>
    public float SmokeSeconds;
    /// <summary>血量分 0–100。</summary>
    public float HpScore;
    /// <summary>用時分 0–100（整數；失敗 0）。</summary>
    public float TimeScore;
    /// <summary>總分 0–100，四捨五入到整數（A18）。失敗記 0，結算畫面顯示「—」。</summary>
    public float TotalScore;
    /// <summary>評級："S" "A" "B" "C" "D"（失敗固定 "D"）。</summary>
    public string Grade;
    /// <summary>頭銜（A18）：S 無菸守護者…D 還在咳嗽中；失敗「被菸霧吞沒」。文字在 ScoreSettings。</summary>
    public string Title;
    /// <summary>是否可以「從第三階段重新挑戰」：失敗、而且結束時在第三階段才是 true（A18）。</summary>
    public bool CanRetryFromPhase3;
    /// <summary>結束時所在的階段。</summary>
    public GamePhase EndPhase;
}

// ───────────── 3.0（第三次檢核）新增 ─────────────

/// <summary>
/// 故事事件的狀態（PhaseManager.GetStoryState、OnStoryStateChanged）。
/// NotStarted 還沒輪到／Requested 已請求（等玩家接受或拒絕）／Refused 拒絕中／InProgress 進行中／Completed 完成。
/// </summary>
public enum StoryState { NotStarted, Requested, Refused, InProgress, Completed }

/// <summary>
/// 小遊戲種類（C 的 MiniGameHost 使用）。
/// Coloring 塗色（故事一）／WordRebuild 文字重組（故事二）／PhotoAlbum 相簿整理（故事三）／AlbumFlip 翻頁動畫（故事三結尾，不用玩家操作）。
/// </summary>
public enum MiniGameType { Coloring = 0, WordRebuild = 1, PhotoAlbum = 2, AlbumFlip = 3 }

/// <summary>
/// 第三階段動態提示的編號（BossHintDirector.OnHintRequested）。每種提示同一局只出現一次（重新挑戰會全部重播）。
/// </summary>
public enum BossHintId
{
    /// <summary>開戰：快捷欄滑入時的操作提示。</summary>
    BattleStart = 0,
    /// <summary>附近有 NPC 在抽菸時攻擊 BOSS（提示先去捏熄菸蒂）。</summary>
    AttackWhileSmoking = 1,
    /// <summary>BOSS 第一次降到地面。</summary>
    BossLanded = 2,
    /// <summary>玩家第一次被菸圈打中。</summary>
    HitBySmokeRing = 3,
    /// <summary>煙霧區密集（玩家 15 公尺內有 3 個以上）：提示口嚼錠。</summary>
    SmokeZonesDense = 4,
    /// <summary>玩家 HP 偏低：提示尼古丁貼片。</summary>
    LowHp = 5,
    /// <summary>所有菸蒂都捏熄了。</summary>
    AllSnuffed = 6
}

/// <summary>
/// 淨化進度增加的來源（GameManager.OnPurificationAdded）。C 的飄字用來決定要不要顯示。
/// </summary>
public enum PurificationSource { Monster, StoryCompleted, Dev }

/// <summary>
/// NPC 頭上圖示的狀態（B、C 使用）。None 不顯示／NeedsHelp 需要幫忙（驚嘆號）／HasReward 有東西要給你。
/// </summary>
public enum NpcIconState { None, NeedsHelp, HasReward }

/// <summary>
/// 一次命中的資料（PlayerAttack.OnHitResolved，A28 起觸發）：近戰命中，以及噴霧打中 BOSS。
/// 打擊回饋、B 的菸怪受擊表現使用。
/// </summary>
public struct HitInfo
{
    /// <summary>（A28）命中的方式：近戰 = DamageSource.PlayerMelee；噴霧 = DamageSource.Spray（只會打到 BOSS）。</summary>
    public DamageSource Source;
    /// <summary>被打中的目標。</summary>
    public IHittable Target;
    /// <summary>被打中的元件（方便取得 GameObject、Transform）。</summary>
    public Component TargetComponent;
    /// <summary>命中點（世界座標）。</summary>
    public Vector3 Point;
    /// <summary>攻擊方向（從玩家指向目標，已正規化）。</summary>
    public Vector3 Direction;
    /// <summary>這一下造成的傷害（菸怪是 1 下；BOSS 近戰是 BossHealth.MeleeDamage、噴霧是噴霧傷害；Blocked 時 0）。</summary>
    public float Damage;
    /// <summary>目標是不是 BOSS。</summary>
    public bool IsBoss;
    /// <summary>是否被擋下（例如 BOSS 在天上、無法消除的菸怪）。</summary>
    public bool Blocked;
}
