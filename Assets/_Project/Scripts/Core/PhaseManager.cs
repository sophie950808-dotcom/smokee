using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 整局流程的導演：新手教學 → 第一階段 → 三個故事事件（20 秒空檔、拒絕幫忙）→ 寶箱 → BOSS → 結局。
/// 和 GameManager 放在同一個物件上，用 PhaseManager.Instance 取得。規格見 docs/INTERFACES.md 第 4 節。
/// A 用事件通知 B、C（OnXxx）；B、C 用 ReportXxx／NotifyXxx 方法回報。
/// 【A11】階段切換、事件順序、空檔（A24 起 20 秒、清完提前）、拒絕狀態、藏寶圖、進入第三階段（含快照）、里程碑、結局 → 勝利已完成。
/// 【A14】BOSS 登場 → 規則視窗 → BOSS 戰的串接；沒有結局動畫（沒人監聽 OnEndingRequested）時直接勝利結算。
/// 【A15】拒絕幫忙：全圖菸怪無法消除（煙霧半徑不擴大）、NPC 台詞 → 警告、換場景時清除拒絕狀態已完成。
///        補生成菸怪在 RefusalMonsterSpawner、全場景統一的暴露值上升在 ExposureSystem。
/// 【A17】寶箱 → 第三階段；沒有人接登場演出／規則視窗時自動跳過；快照記下背包道具。
/// 【A24 完成】淨化改故事完成制（每段 +100，只加一次）；菸怪淨化值改由 GameManager 依類別決定；
///        空檔 20 秒（_storyGapSeconds），空檔菸怪清完提前結束（B 的生成器呼叫 NotifyEventGapMonstersCleared）。
/// 【A27 完成】取消規則介紹視窗：登場演出結束（或 B16 還沒接上）→ 直接開戰（OnBossFightStarted 只觸發一次）；
///        重新挑戰時登場動畫可以「按左鍵跳過」（StartPhase3(isRetry: true)，A19 呼叫）。
/// 【A19 完成】從第三階段重新挑戰：場景重新載入後（Phase3Checkpoint.IsRetryPending）等一幀，直接從第三階段起點開始。
/// 【A30 完成】開發者跳關（故事一／二／三前、寶箱前、第三階段）一律重新載入場景，再依 Phase3Checkpoint.PendingDevJump 套用狀態。
/// </summary>
public class PhaseManager : MonoBehaviour
{
    /// <summary>場景中唯一的 PhaseManager。</summary>
    public static PhaseManager Instance { get; private set; }

    /// <summary>故事事件的數量（事件一、二、三）。</summary>
    public const int StoryEventCount = 3;

    private const string PhaseHintSource = "Phase";
    private static readonly int[] MilestonePercents = { 20, 60, 100 };

    /// <summary>目前這個故事事件進行到哪裡。</summary>
    private enum EventStage { None, Requested, Refused, InProgress, Completed }

    /// <summary>第三階段 BOSS 戰的開場進行到哪裡（3.0：登場演出 → 戰鬥，沒有規則視窗）。</summary>
    private enum BossFlowStage { None, Intro, Fight }

    /// <summary>跳過登場時鎖住操作一幀用的 key（避免跳過的那一下左鍵變成攻擊）。</summary>
    private const string BossIntroSkipLockKey = "BossIntroSkip";

    // A24：各類菸怪的淨化值搬到 GameManager 的 Inspector（類別制，GameManager.GetMonsterUnits）

    [Header("淨化值（整數，1000 = 100%）")]
    [Tooltip("第一階段淨化目標（20% = 200），達到後 NPC 跑來求救")]
    [SerializeField] private int _phase1TargetUnits = 200;

    [Header("故事事件")]
    [Tooltip("（3.0）故事一、二完成後的空檔秒數；時間到或空檔菸怪清完（先發生的為準）→ 下一位 NPC 求救。" +
             "暫停選單、中斷期間不倒數。A24 從舊欄位 _eventGapSeconds（40）改名，場景裡存的舊值會被忽略")]
    [SerializeField] private float _storyGapSeconds = 20f;

    [Tooltip("（3.0）每段故事完成時增加的淨化值（100 = 10%），每段只加一次")]
    [SerializeField] private int _storyCompletedUnits = 100;

    [Tooltip("（3.0）故事三阿公身旁的菸怪數量（淨化 0，只用在總和檢查）")]
    [SerializeField] private int _storyMonsterCount = 3;

    [Tooltip("（3.0）每段空檔生成幾隻菸怪（B 生成，只用在總和檢查）")]
    [SerializeField] private int _gapMonstersPerGap = 2;

    [Header("拒絕幫忙（A15）")]
    [Tooltip("拒絕當下（含再拒絕一次），跟著玩家的 NPC 說的話。B 監聽 OnRefusalNpcLine 顯示")]
    [TextArea]
    [SerializeField] private string _refusalNpcLine = "再這樣下去，整個城市都要被二手菸淹沒了啦……";

    [Tooltip("NPC 講完之後，畫面顯示的警告文字（Toast）")]
    [TextArea]
    [SerializeField] private string _refusalWarning = "因為無情地拒絕幫忙，城市煙霧瀰漫……再這樣下去會有生命危險！";

    [Tooltip("警告文字顯示幾秒")]
    [SerializeField] private float _refusalWarningSeconds = 4f;

    [Tooltip("沒有人監聽 OnRefusalNpcLine 時（B12 接上前），NPC 台詞改用 Toast 顯示幾秒，之後接著顯示警告（暫停計時期間不倒數）")]
    [SerializeField] private float _fallbackNpcLineSeconds = 3f;

    [Header("任務提示文字")]
    [Tooltip("第一階段的任務提示")]
    [SerializeField] private string _phase1Hint = "消滅所有的煙怪吧！";

    [Tooltip("進入第二階段時的任務提示")]
    [SerializeField] private string _phase2Hint = "城市中還有很多需要幫助的人，快去看看吧！";

    [Tooltip("拿到藏寶圖後的任務提示")]
    // 2026-12-22 改名（原本 _treasureMapHint）：場景裡存著舊文字，改名後直接用這裡的新文字，不用到 Inspector 改
    [SerializeField] private string _treasureStageHint = "到吸菸室裡看看吧！";

    [Header("BOSS 登場跳過（A27，只有重新挑戰時）")]
    [Tooltip("C 的跳過提示還沒接上（沒有人監聽 OnBossIntroSkipHintChanged）時，用 Toast 暫代顯示的文字")]
    [SerializeField] private string _bossIntroSkipHint = "按左鍵跳過";

    [Tooltip("暫代用的 Toast 顯示幾秒")]
    [SerializeField] private float _bossIntroSkipToastSeconds = 4f;

    [Header("開發者跳關（A30）")]
    [Tooltip("跳到寶箱前時，玩家站在寶箱正前方（寶箱的藍色 Z 軸方向）幾公尺")]
    [SerializeField] private float _devChestStandDistance = 3f;

    private GamePhase _currentPhase = GamePhase.Opening;
    private int _currentEventIndex = -1;
    private EventStage _eventStage = EventStage.None;
    private bool _isInEventGap = false;
    private int _eventGapIndex = -1;
    private float _eventGapRemaining = 0f;
    private bool _isHelpRefused = false;
    private bool _isWaitingRefusalLine = false;
    private float _refusalElapsed = 0f;
    private float _fallbackLineRemaining = -1f;
    private bool _hasTreasureMap = false;
    private BossFlowStage _bossFlowStage = BossFlowStage.None;
    // A27：這次登場能不能按左鍵跳過（只有重新挑戰、而且有登場演出時）
    private bool _isBossIntroSkippable = false;
    private bool _isSkipHintShown = false;
    private bool _wasBossIntroSkipped = false;
    private bool _isSkipLockHeld = false;
    private int _skipLockFrame = -1;
    private readonly bool[] _milestoneReached = new bool[MilestonePercents.Length];
    // A24：每段故事是否已經加過「故事完成」的淨化值（每段只加一次）
    private readonly bool[] _storyRewarded = new bool[StoryEventCount];
    private GameManager _subscribedGameManager;
    private RouteManager _subscribedRouteManager;

    /// <summary>目前階段。</summary>
    public GamePhase CurrentPhase => _currentPhase;

    /// <summary>目前（或下一個）故事事件編號 0、1、2；還沒到第二階段時 -1。</summary>
    public int CurrentEventIndex => _currentEventIndex;

    /// <summary>目前的故事事件是否已經接下、正在進行（傳送、打菸怪、故事）。</summary>
    public bool IsEventInProgress => _eventStage == EventStage.InProgress;

    /// <summary>是否在兩段故事之間的空檔（3.0：20 秒，空檔菸怪清完提前結束）。</summary>
    public bool IsInEventGap => _isInEventGap;

    /// <summary>空檔還剩幾秒（暫停選單、中斷期間不倒數）。</summary>
    public float EventGapRemaining => _eventGapRemaining;

    /// <summary>（A24）【開發者工具用】第 index 段故事是否已經加過「故事完成」的淨化值。開發者直接跳到第三階段時不會加。</summary>
    public bool IsStoryRewarded(int index)
    {
        return index >= 0 && index < StoryEventCount && _storyRewarded[index];
    }

    /// <summary>玩家目前是否拒絕幫忙中。</summary>
    public bool IsHelpRefused => _isHelpRefused;

    /// <summary>拒絕期間菸怪的煙霧倍率。A15 決定拒絕時煙霧不擴大，固定 1（= SmokeSource.RefusalMultiplier）。</summary>
    [Obsolete("3.0 取消煙霧範圍擴大（拒絕改成無法消除的菸怪），A25 之後刪除。")]
    public float RefusalSmokeMultiplier => SmokeSource.RefusalMultiplier;

    /// <summary>（3.0）每段故事完成時增加的淨化值（預設 100 = 10%）。</summary>
    public int StoryCompletedUnits => _storyCompletedUnits;

    /// <summary>（3.0）已完成幾段故事（0–3）。</summary>
    public int CompletedStoryCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < StoryEventCount; i++)
            {
                if (GetStoryState(i) == StoryState.Completed)
                {
                    count++;
                }
            }
            return count;
        }
    }

    /// <summary>【開發者工具用】是否正在等 NPC 講完拒絕台詞（講完才顯示警告）。</summary>
    public bool IsWaitingRefusalLine => _isWaitingRefusalLine;

    /// <summary>【開發者工具用】A25：這次拒絕已經持續幾秒（中斷、暫停時不算；再拒絕一次不重算；沒有拒絕時 0）。</summary>
    public float RefusalElapsedSeconds => _refusalElapsed;

    /// <summary>是否已經拿到藏寶圖（事件三完成）。</summary>
    public bool HasTreasureMap => _hasTreasureMap;

    /// <summary>
    /// （A27）現在的 BOSS 登場動畫能不能按左鍵跳過。
    /// 只有「從第三階段重新挑戰」時、登場動畫播放中才是 true（第一次進入第三階段不能跳過）。
    /// </summary>
    public bool IsBossIntroSkippable => _isBossIntroSkippable && _bossFlowStage == BossFlowStage.Intro;

    /// <summary>階段改變時觸發。參數：新階段。HUD、小地圖、B 的菸怪生成、BOSS 監聽。</summary>
    public event Action<GamePhase> OnPhaseChanged;

    /// <summary>淨化進度第一次達到里程碑時觸發（每個只觸發一次）。參數：20、60、100（%）。</summary>
    public event Action<int> OnPurificationMilestone;

    /// <summary>要第 n 個故事事件的 NPC 跑來求救時觸發。參數：事件編號 0/1/2。B 的 StoryEventDirector 監聽。</summary>
    public event Action<int> OnStoryEventRequested;

    /// <summary>空檔開始時觸發。參數：空檔編號 0（故事一後）/1（故事二後）。B 在街上生成 2 隻空檔菸怪（Group = EventGap）。</summary>
    public event Action<int> OnEventGapStarted;

    /// <summary>空檔結束時觸發（20 秒到，或空檔菸怪清完提前）。參數：空檔編號。緊接著會觸發 OnStoryEventRequested(下一個)。</summary>
    public event Action<int> OnEventGapEnded;

    /// <summary>拒絕幫忙狀態改變時觸發。true = 開始拒絕（NPC 跟著玩家）；false = 接下任務、恢復。</summary>
    public event Action<bool> OnHelpRefusedChanged;

    /// <summary>
    /// 拒絕當下（含再拒絕一次）要 NPC 說話時觸發。參數：事件編號、台詞。
    /// B 讓跟著玩家的 NPC 說這句話，講完呼叫 NotifyRefusalNpcLineFinished()，PhaseManager 才顯示警告。
    /// 沒有人監聽時，PhaseManager 自己用 Toast 顯示台詞，幾秒後接著顯示警告。
    /// </summary>
    public event Action<int, string> OnRefusalNpcLine;

    /// <summary>拿到藏寶圖時觸發（寶箱出現、小地圖顯示寶箱）。</summary>
    public event Action OnTreasureMapObtained;

    /// <summary>要播 BOSS 登場動畫時觸發（進入第三階段時；重新挑戰時也會再觸發）。B 監聽。</summary>
    public event Action OnBossIntroRequested;


    /// <summary>
    /// （A27）「按左鍵跳過」提示要顯示（true）或隱藏（false）時觸發。只有重新挑戰時的登場動畫會出現。
    /// C 監聽，在畫面右下角顯示「按左鍵跳過」。沒有人監聽時 A 暫時用 Toast 顯示。
    /// </summary>
    public event Action<bool> OnBossIntroSkipHintChanged;

    /// <summary>
    /// （A27）玩家按左鍵跳過登場動畫時觸發（緊接著就是 OnBossFightStarted）。
    /// B16 監聽：立刻停止動畫、把 BOSS 和吸菸者放到動畫結束的位置、放開自己的 "Cutscene" 鎖。
    /// 跳過時 B 不用再呼叫 NotifyBossIntroFinished()（呼叫了也會被忽略）。
    /// </summary>
    public event Action OnBossIntroSkipped;

    /// <summary>
    /// （3.0）故事狀態改變時觸發。參數：故事編號 0/1/2、新狀態。
    /// 觸發時機：NPC 請求、接受、第一次拒絕、完成；開發者跳到第三階段時，沒完成的故事會一起變成 Completed。
    /// B 的 NPC 頭上圖示、C 的小地圖可以監聽。
    /// </summary>
    public event Action<int, StoryState> OnStoryStateChanged;

    /// <summary>
    /// （3.0）BOSS 戰正式開始時觸發，每場只觸發一次：登場動畫結束（或被跳過、或沒有登場動畫）後直接開戰。
    /// C 的快捷欄從下方滑入、BossHintDirector 開始計時；緊接著 BossController.StartFight()。
    /// </summary>
    public event Action OnBossFightStarted;

    /// <summary>BOSS 被打倒、要播結局動畫時觸發。B 監聽，播完呼叫 NotifyEndingFinished()。</summary>
    public event Action OnEndingRequested;

    /// <summary>
    /// 每次進入 Play 時先清掉 static 的 Instance。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[PhaseManager] 場景中有超過一個 PhaseManager，請只保留一個。", this);
            return;
        }
        Instance = this;

        // 拒絕狀態放在 SmokeSource 的 static 變數，重新載入場景不會自己清掉 → 新場景一開始先清回初始值
        SmokeSource.ResetRefusalState();
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        CheckUnitsTotal();

        // GameManager、RouteManager 的 Instance 在 Awake 就設定好了
        _subscribedGameManager = GameManager.Instance;
        if (_subscribedGameManager != null)
        {
            _subscribedGameManager.OnProgressChanged += HandleProgressChanged;
        }
        else
        {
            Debug.LogWarning("[PhaseManager] 場景裡找不到 GameManager，階段流程無法運作。", this);
        }

        _subscribedRouteManager = RouteManager.Instance;
        if (_subscribedRouteManager != null)
        {
            _subscribedRouteManager.OnOpeningFinished += HandleOpeningFinished;
        }

        // A19：從第三階段重新挑戰（或開發者一開場就跳）→ 等一幀，讓所有物件的 Start 都跑完、監聽都接好，再套用起點
        if (Phase3Checkpoint.IsRetryPending)
        {
            DevJumpTarget jump = Phase3Checkpoint.PendingDevJump;
            if (jump != DevJumpTarget.None && jump != DevJumpTarget.Phase3)
            {
                // A30：開發者跳到故事前、寶箱前
                StartCoroutine(BeginFromDevJumpNextFrame(jump));
            }
            else
            {
                StartCoroutine(BeginFromPhase3CheckpointNextFrame());
            }
        }
    }

    /// <summary>
    /// A30：場景重新載入後套用開發者跳關（故事一／二／三開始前、寶箱前），狀態和正常玩到那裡一致（DECISIONS 3.0-D51）：
    /// 淨化 = 第一階段 200 + 每段完成的故事 100 + 已過的空檔各 2 隻 × 25；背包 = 已完成故事給的道具；HP 滿、暴露值 0；
    /// 序章視為看過、教學菸怪收起來；然後切到第二階段，請求那段故事（NPC 跑來求救）或拿到藏寶圖（寶箱出現）。
    /// </summary>
    private System.Collections.IEnumerator BeginFromDevJumpNextFrame(DevJumpTarget target)
    {
        yield return null;

        float carriedElapsedTime = Phase3Checkpoint.CarriedElapsedTime;
        Phase3Checkpoint.ConsumePendingRetry();

        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            Debug.LogWarning("[PhaseManager] 開發者跳關：場景裡沒有 GameManager，已取消。", this);
            yield break;
        }

        // 已完成幾段故事：故事一前 0、故事二前 1、故事三前 2、寶箱前 3
        int completed = target == DevJumpTarget.Story1 ? 0
            : target == DevJumpTarget.Story2 ? 1
            : target == DevJumpTarget.Story3 ? 2
            : StoryEventCount;
        int gapsPassed = Mathf.Min(completed, StoryEventCount - 1);
        int units = _phase1TargetUnits
                    + completed * _storyCompletedUnits
                    + gapsPassed * _gapMonstersPerGap * gameManager.GetMonsterUnits(MonsterGroup.EventGap);

        PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
        Phase3Snapshot state = new Phase3Snapshot
        {
            Hp = playerHealth != null ? playerHealth.MaxHp : 100f,
            ItemsCaptured = true,
            IsDefault = true,
        };
        state.Items.Add(new ItemStack(ItemType.NicotinePatch, completed >= 1 ? 1 : 0));
        state.Items.Add(new ItemStack(ItemType.NicotineGum, completed >= 2 ? 1 : 0));
        state.Items.Add(new ItemStack(ItemType.NicotineSpray, 0));

        bool hasPose = TryGetDevJumpPose(target, out Vector3 position, out Quaternion rotation);

        // 序章視為看過（之後按「重新開始」直接回到開場選擇，和正常玩到這裡一樣）
        RouteManager.MarkPrologueSeen();

        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.HideTutorialMonsterForPhase3Start();
        }

        Debug.Log("[PhaseManager] 開發者跳關：" + target + "（已完成 " + completed + " 段故事，淨化 " + units + "）。", this);
        if (!gameManager.BeginFromDevJump(state, carriedElapsedTime, units, hasPose, position, rotation))
        {
            yield break;
        }

        for (int i = 0; i < completed && i < StoryEventCount; i++)
        {
            _storyRewarded[i] = true;
        }

        SetPhase(GamePhase.Phase2);
        TaskHint.SetTask(PhaseHintSource, _phase2Hint);

        if (completed >= StoryEventCount)
        {
            // 寶箱前：三段故事都完成、拿到藏寶圖（寶箱出現、任務提示改成找寶箱）
            _currentEventIndex = StoryEventCount - 1;
            _eventStage = EventStage.Completed;
            for (int i = 0; i < StoryEventCount; i++)
            {
                OnStoryStateChanged?.Invoke(i, StoryState.Completed);
            }
            GrantTreasureMap();
        }
        else
        {
            // 故事 n 開始前：前面的故事已完成 → 請求故事 n（B 的 StoryEventDirector 讓 NPC 跑來求救）
            _currentEventIndex = completed;
            for (int i = 0; i < completed; i++)
            {
                OnStoryStateChanged?.Invoke(i, StoryState.Completed);
            }
            RequestStoryEvent(completed);
        }
    }

    /// <summary>
    /// A30：開發者跳關時玩家要放在哪裡。故事前：B 的 StoryEventDirector.streetReturnPoint（故事結束回到的街道點，只讀），
    /// 沒有時用 Phase3StartPoint；寶箱前：寶箱正前方 _devChestStandDistance 公尺、面向寶箱，沒有寶箱時用 Phase3StartPoint。
    /// 都找不到時回傳 false（玩家留在出生點）。
    /// </summary>
    private bool TryGetDevJumpPose(DevJumpTarget target, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;

        if (target == DevJumpTarget.TreasureChest && TreasureChest.Instance != null)
        {
            Transform chest = TreasureChest.Instance.transform;
            Vector3 forward = chest.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();
            position = chest.position + forward * _devChestStandDistance;
            rotation = Quaternion.LookRotation(-forward, Vector3.up);
            return true;
        }

        if (target != DevJumpTarget.TreasureChest)
        {
            StoryEventDirector director = StoryEventDirector.Instance;
            if (director != null && director.streetReturnPoint != null)
            {
                position = director.streetReturnPoint.position;
                rotation = director.streetReturnPoint.rotation;
                return true;
            }
        }

        Phase3StartPoint startPoint = FindFirstObjectByType<Phase3StartPoint>();
        if (startPoint != null)
        {
            position = startPoint.transform.position;
            rotation = startPoint.transform.rotation;
            return true;
        }
        return false;
    }

    /// <summary>
    /// A19：場景重新載入後從第三階段起點開始：
    /// 藏起教學菸怪 → GameManager 還原 HP、道具、用時、玩家位置（OnPhase3Retry）→ StartPhase3（重新挑戰時登場可跳過）。
    /// </summary>
    private System.Collections.IEnumerator BeginFromPhase3CheckpointNextFrame()
    {
        yield return null;

        bool isDevStart = Phase3Checkpoint.IsPendingDevStart;
        Phase3Snapshot snapshot = Phase3Checkpoint.Snapshot;
        float carriedElapsedTime = Phase3Checkpoint.CarriedElapsedTime;
        Phase3Checkpoint.ConsumePendingRetry();

        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || snapshot == null)
        {
            Debug.LogWarning("[PhaseManager] 要從第三階段起點開始，但場景裡沒有 GameManager 或沒有快照，已取消。", this);
            yield break;
        }

        // A30：開發者跳關時序章視為看過（之後按「重新開始」直接回到開場選擇）
        if (isDevStart)
        {
            RouteManager.MarkPrologueSeen();
        }

        // 教學不會進行：車庫裡的教學菸怪收起來，不留在場上
        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.HideTutorialMonsterForPhase3Start();
        }

        Debug.Log("[PhaseManager] 從第三階段起點開始（" + (isDevStart ? "開發者跳關" : "第 " + Phase3Checkpoint.RetryCount + " 次重新挑戰") + "）。", this);
        if (!gameManager.BeginFromPhase3Checkpoint(snapshot, carriedElapsedTime))
        {
            yield break;
        }

        // 開發者跳關視為第一次進入（登場不能跳過）；真正的重新挑戰可以按左鍵跳過（DECISIONS 3.0-D17）
        StartPhase3(isRetry: !isDevStart);
    }

    private void OnDestroy()
    {
        if (_subscribedGameManager != null)
        {
            _subscribedGameManager.OnProgressChanged -= HandleProgressChanged;
        }
        if (_subscribedRouteManager != null)
        {
            _subscribedRouteManager.OnOpeningFinished -= HandleOpeningFinished;
        }

        if (Instance == this)
        {
            // 離開場景（重新開始、重新挑戰、回主選單）時清掉拒絕狀態，不留到下一個場景（不觸發事件）
            SmokeSource.ResetRefusalState();
            Instance = null;
        }
    }

    private void Update()
    {
        if (Instance == this)
        {
            UpdateBossIntroSkip();
            UpdateRefusalElapsed();
        }

        if (Instance != this || (!_isInEventGap && _fallbackLineRemaining <= 0f))
        {
            return;
        }

        GameManager gameManager = GameManager.Instance;
        // 暫停選單（Paused）、暫停計時（對話、傳送、「要幫忙嗎？」視窗…）期間空檔、拒絕台詞的備用計時都不倒數
        if (gameManager == null || gameManager.State != GameState.Playing || gameManager.IsTimerPaused)
        {
            return;
        }

        if (_fallbackLineRemaining > 0f)
        {
            _fallbackLineRemaining -= Time.deltaTime;
            if (_fallbackLineRemaining <= 0f)
            {
                ShowRefusalWarning();
            }
        }

        if (!_isInEventGap)
        {
            return;
        }

        _eventGapRemaining = Mathf.Max(0f, _eventGapRemaining - Time.deltaTime);
        if (_eventGapRemaining <= 0f)
        {
            EndEventGap();
        }
    }

    /// <summary>
    /// 【即將移除】這隻菸怪要給多少淨化值。A24 起數值放在 GameManager（類別制），這裡只是轉呼叫
    /// GameManager.GetMonsterUnits(group)；indexInGroup 不再使用。
    /// </summary>
    [Obsolete("A24 改成類別制：菸怪設定 Group，被擊敗時呼叫 GameManager.AddMonsterPurification(Group)；查數值用 GameManager.GetMonsterUnits(group)。I5 確認沒人用後刪除。")]
    public int GetMonsterUnits(MonsterGroup group, int indexInGroup)
    {
        return GameManager.Instance != null ? GameManager.Instance.GetMonsterUnits(group) : 0;
    }

    /// <summary>淨化進度是否已經達到過某個里程碑（20、60、100）。</summary>
    public bool HasReachedMilestone(int percent)
    {
        for (int i = 0; i < MilestonePercents.Length; i++)
        {
            if (MilestonePercents[i] == percent)
            {
                return _milestoneReached[i];
            }
        }
        return false;
    }

    /// <summary>
    /// 開始新手教學：GameManager 進入 Playing、階段切到 Tutorial、呼叫 TutorialManager.BeginTutorial()。
    /// 平常由 RouteManager 的「開場結束（拒絕路線）」自動觸發；GameManager 的開發者自動開始也會呼叫。只在 Opening 階段有效。
    /// </summary>
    public void BeginTutorialPhase()
    {
        GameManager gameManager = GameManager.Instance;
        if (_currentPhase != GamePhase.Opening || gameManager == null || gameManager.State != GameState.Opening)
        {
            return;
        }

        SetPhase(GamePhase.Tutorial);
        gameManager.BeginRun();

        TutorialManager tutorialManager = TutorialManager.Instance;
        if (tutorialManager != null)
        {
            tutorialManager.BeginTutorial();
        }
        else
        {
            Debug.LogWarning("[PhaseManager] 場景裡沒有 TutorialManager：教學不會進行，請用開發者按鍵 F1 完成教學。", this);
        }
    }

    /// <summary>
    /// 【給 A12 的 TutorialManager】新手教學完成 → 第一階段開始：用時、HP、暴露值、淨化重設（OnRunReset），
    /// 任務提示「消滅所有的煙怪吧！」。只在 Tutorial 階段有效。
    /// </summary>
    public void NotifyTutorialFinished()
    {
        if (_currentPhase != GamePhase.Tutorial)
        {
            Debug.Log("[PhaseManager] 不在新手教學階段（目前 " + _currentPhase + "），NotifyTutorialFinished 已忽略。", this);
            return;
        }

        SetPhase(GamePhase.Phase1);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetRunForPhase1();
        }
        TaskHint.SetTask(PhaseHintSource, _phase1Hint);
    }

    /// <summary>【B 的 StoryEventDirector 呼叫】事件一對話結束（強制）、或事件二、三按「幫忙」時（拒絕後重新接受也是這個）。</summary>
    public void ReportEventAccepted(int index)
    {
        if (!IsCurrentEvent(index, "ReportEventAccepted"))
        {
            return;
        }
        if (_eventStage != EventStage.Requested && _eventStage != EventStage.Refused)
        {
            Debug.LogWarning("[PhaseManager] 事件 " + index + " 目前是 " + _eventStage + "，不能接受，已忽略。", this);
            return;
        }

        if (_isHelpRefused)
        {
            SetHelpRefused(false);
        }
        _eventStage = EventStage.InProgress;
        Debug.Log("[PhaseManager] 接下事件 " + index + "。", this);
        OnStoryStateChanged?.Invoke(index, StoryState.InProgress);
    }

    /// <summary>
    /// （3.0）查詢某段故事的狀態。index 0/1/2；超出範圍回傳 NotStarted。
    /// 比目前編號小的一律 Completed，比目前編號大的一律 NotStarted。
    /// </summary>
    public StoryState GetStoryState(int index)
    {
        if (index < 0 || index >= StoryEventCount)
        {
            return StoryState.NotStarted;
        }
        if (_currentEventIndex < 0 || index > _currentEventIndex)
        {
            return StoryState.NotStarted;
        }
        if (index < _currentEventIndex)
        {
            return StoryState.Completed;
        }

        switch (_eventStage)
        {
            case EventStage.Requested:
                return StoryState.Requested;
            case EventStage.Refused:
                return StoryState.Refused;
            case EventStage.InProgress:
                return StoryState.InProgress;
            case EventStage.Completed:
                return StoryState.Completed;
            default:
                return StoryState.NotStarted;
        }
    }

    /// <summary>（3.0）某段故事是否已完成。</summary>
    public bool IsStoryCompleted(int index)
    {
        return GetStoryState(index) == StoryState.Completed;
    }

    /// <summary>（3.0）某段故事能不能拒絕：只有故事二、三（index 1、2）可以；故事一的選項 B 只改台詞。</summary>
    public bool CanRefuse(int index)
    {
        return index == 1 || index == 2;
    }

    /// <summary>【B 的 StoryEventDirector 呼叫】事件二、三按「拒絕」時（可以重複拒絕）。事件一不能拒絕。</summary>
    public void ReportHelpRefused(int index)
    {
        if (!IsCurrentEvent(index, "ReportHelpRefused"))
        {
            return;
        }
        if (index == 0)
        {
            Debug.LogWarning("[PhaseManager] 事件一是強制進行，不能拒絕，已忽略。", this);
            return;
        }
        if (_eventStage == EventStage.Refused)
        {
            // 維持拒絕中（暴露值、補生成菸怪繼續，不重新開始），NPC 台詞與警告再出現一次
            Debug.Log("[PhaseManager] 事件 " + index + " 再次拒絕（維持拒絕中）。", this);
            StartRefusalLines();
            return;
        }
        if (_eventStage != EventStage.Requested)
        {
            Debug.LogWarning("[PhaseManager] 事件 " + index + " 目前是 " + _eventStage + "，不能拒絕，已忽略。", this);
            return;
        }

        _eventStage = EventStage.Refused;
        SetHelpRefused(true);
        Debug.Log("[PhaseManager] 拒絕事件 " + index + "。", this);
        OnStoryStateChanged?.Invoke(index, StoryState.Refused);
    }

    /// <summary>
    /// 【B 的 StoryEventDirector 呼叫】給完道具、傳送回街道之後。
    /// （A24）淨化 +100（每段只加一次；重複回報會被忽略）→ 故事一、二 → 開始 20 秒空檔；故事三 → 拿到藏寶圖。
    /// </summary>
    public void ReportEventCompleted(int index)
    {
        if (!IsCurrentEvent(index, "ReportEventCompleted"))
        {
            return;
        }
        if (_eventStage != EventStage.InProgress)
        {
            Debug.LogWarning("[PhaseManager] 事件 " + index + " 目前是 " + _eventStage + "（還沒接下或已經完成），不能完成，已忽略。", this);
            return;
        }

        _eventStage = EventStage.Completed;
        Debug.Log("[PhaseManager] 完成事件 " + index + "。", this);

        // A24：故事完成制，每段 +100（只加一次）
        if (!_storyRewarded[index])
        {
            _storyRewarded[index] = true;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddPurification(_storyCompletedUnits, PurificationSource.StoryCompleted);
            }
        }

        OnStoryStateChanged?.Invoke(index, StoryState.Completed);

        if (index < StoryEventCount - 1)
        {
            StartEventGap(index);
        }
        else
        {
            GrantTreasureMap();
        }
    }

    /// <summary>【B 的 BOSS 登場演出呼叫】登場動畫播完時 → 直接開始 BOSS 戰（3.0 沒有規則視窗）。只在第三階段登場中有效。</summary>
    public void NotifyBossIntroFinished()
    {
        if (_wasBossIntroSkipped && _bossFlowStage == BossFlowStage.Fight)
        {
            // 玩家已經按左鍵跳過、BOSS 戰已經開始：B 的動畫結束回報不用再處理
            return;
        }
        if (_currentPhase != GamePhase.Phase3 || _bossFlowStage != BossFlowStage.Intro)
        {
            Debug.LogWarning("[PhaseManager] 不在 BOSS 登場中（階段 " + _currentPhase + "，" + _bossFlowStage + "），NotifyBossIntroFinished 已忽略。", this);
            return;
        }

        StartBossFight();
    }

    /// <summary>
    /// 【只給 A 的 DevTools】跳過登場演出，直接開始 BOSS 戰。只在第三階段、BOSS 登場中（戰鬥還沒開始）時有效。
    /// </summary>
    public void DevStartBossFight()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }
        if (_currentPhase != GamePhase.Phase3 || _bossFlowStage != BossFlowStage.Intro)
        {
            Debug.Log("[PhaseManager] 開發者開始 BOSS 戰：要先進入第三階段（Shift+2），而且 BOSS 戰還沒開始（目前 "
                      + _currentPhase + "，" + _bossFlowStage + "）。", this);
            return;
        }

        Debug.Log("[PhaseManager] 開發者開始 BOSS 戰（跳過登場演出）。", this);
        StartBossFight();
    }

    /// <summary>【B 的結局演出呼叫】結局動畫播完 → 勝利結算。只在 Ending 階段有效。</summary>
    public void NotifyEndingFinished()
    {
        if (_currentPhase != GamePhase.Ending)
        {
            Debug.Log("[PhaseManager] 不在結局階段（目前 " + _currentPhase + "），NotifyEndingFinished 已忽略。", this);
            return;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.FinishWithVictory();
        }
    }

    /// <summary>
    /// 【只給 A 的 TreasureChest（A17）】寶箱打開 → 進入第三階段。只在第二階段、拿到藏寶圖後有效，只有第一次有效。
    /// 淨化設為 60% 並鎖住；第一次進入時存下快照；觸發 OnPhaseChanged(Phase3)、OnBossIntroRequested。
    /// </summary>
    public void EnterPhase3()
    {
        if (_currentPhase != GamePhase.Phase2 || !_hasTreasureMap)
        {
            Debug.LogWarning("[PhaseManager] 只有第二階段、拿到藏寶圖後才能進入第三階段（目前 " + _currentPhase
                             + "，藏寶圖：" + _hasTreasureMap + "），已忽略。", this);
            return;
        }

        StartPhase3();
    }

    /// <summary>
    /// 【只給 A 的 DevTools】直接跳到第三階段（Shift+2）。
    /// 【A30】任何狀態都改成重新載入場景，走和重新挑戰相同的起點流程（對話、小遊戲、故事演出中按也不會留下殘局）：
    /// 已經有第一次進入的快照就用它；第一、二階段中按、還沒有快照時，用當下的 HP 與道具（沒有噴霧補 1 個）；
    /// 其他情況（開場、教學、結算後）用預設快照（HP 100、三種道具各 1）。用時接續（開場、教學中從 0 開始）。登場不能跳過。
    /// </summary>
    public void DevJumpToPhase3()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }

        Phase3Snapshot fallback = null;
        GameState state = gameManager.State;
        bool inRun = state == GameState.Playing || state == GameState.Paused;
        if (inRun && (_currentPhase == GamePhase.Phase1 || _currentPhase == GamePhase.Phase2))
        {
            // 和正常進入一樣用當下的 HP 與道具；跳過了寶箱，所以沒有噴霧補一個
            fallback = CaptureSnapshot(gameManager);
            if (fallback.ItemsCaptured)
            {
                for (int i = 0; i < fallback.Items.Count; i++)
                {
                    if (fallback.Items[i].Type == ItemType.NicotineSpray && fallback.Items[i].Count <= 0)
                    {
                        fallback.Items[i] = new ItemStack(ItemType.NicotineSpray, 1);
                    }
                }
            }
        }

        gameManager.DevReloadToPhase3(fallback);
    }

    /// <summary>
    /// 【只給 A 的 DevTools】（A30）跳到寶箱前（Shift+0）：重新載入場景，三段故事完成、淨化 600、拿到藏寶圖、
    /// 背包貼片 1 與口嚼錠 1，玩家站在寶箱前方。任何狀態都可以按。
    /// </summary>
    public void DevJumpToTreasureChest()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }
        gameManager.DevReloadToJump(DevJumpTarget.TreasureChest);
    }

    /// <summary>
    /// 【只給 A 的 DevTools】「直接打開寶箱」用：把打開寶箱需要的條件補齊（淨化至少 60%、拿到藏寶圖）。
    /// 回傳 false 代表現在不能準備（不在第一、二階段）。之後由 DevTools 呼叫 TreasureChest.Interact() 走正式流程。
    /// </summary>
    public bool DevPrepareTreasureChest()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return false;
        }
        if (gameManager.State != GameState.Playing
            || (_currentPhase != GamePhase.Phase1 && _currentPhase != GamePhase.Phase2))
        {
            Debug.Log("[PhaseManager] 開發者打開寶箱：只支援第一、二階段（目前 " + _currentPhase
                      + "）；教學中請先按 F1。", this);
            return false;
        }

        if (gameManager.PurificationUnits < GameManager.Phase3PurificationUnits)
        {
            // 第一階段時，淨化變化會自動進入第二階段
            gameManager.DevSetPurification(GameManager.Phase3PurificationUnits);
        }
        GrantTreasureMap();
        return _currentPhase == GamePhase.Phase2;
    }

    /// <summary>
    /// 【只給 A 的 DevTools】直接開始／結束拒絕幫忙狀態（不檢查事件順序）。
    /// 和真的拒絕一樣：IsHelpRefused、OnHelpRefusedChanged、NPC 台詞與警告、全城暴露值上升、補生成菸怪、菸怪無法消除（A25：煙霧範圍不擴大）。
    /// 只在遊戲進行中、第三階段以前有效。
    /// </summary>
    public void DevSetRefusal(bool refused)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }
        if (gameManager.State != GameState.Playing
            || _currentPhase == GamePhase.Phase3 || _currentPhase == GamePhase.Ending)
        {
            Debug.Log("[PhaseManager] 開發者拒絕效果：只在遊戲進行中、第三階段以前有效（目前 " + _currentPhase + "）。", this);
            return;
        }
        if (_isHelpRefused == refused)
        {
            Debug.Log("[PhaseManager] 開發者拒絕效果：已經是「" + (refused ? "拒絕中" : "沒有拒絕") + "」。", this);
            return;
        }

        Debug.Log("[PhaseManager] 開發者" + (refused ? "開始" : "結束") + "拒絕效果。", this);
        SetHelpRefused(refused);
    }

    /// <summary>【只給 A 的 DevTools】把空檔的剩餘秒數直接設成指定值（不用每次等 20 秒）。</summary>
    public void DevSetEventGapRemaining(float seconds)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode || !_isInEventGap)
        {
            return;
        }
        _eventGapRemaining = Mathf.Max(0f, seconds);
    }

    /// <summary>
    /// 【只給 A 的 DevTools】直接跳到第 n 段故事開始前（index 0/1/2，Shift+7／8／9）。
    /// 【A30】改成重新載入場景後套用狀態（取代 A21 的場景內跳關）：任何狀態都可以按（含故事演出、對話、小遊戲、結算畫面）。
    /// 淨化、背包、已完成的故事和正常玩到那裡一致（故事一前 200；故事二前 350、貼片；故事三前 500、貼片、口嚼錠），
    /// HP 滿、暴露值 0、用時接續，舊的第三階段快照會清掉。之後走正式流程：OnStoryEventRequested → NPC 跑來求救。
    /// </summary>
    public void DevJumpToStory(int index)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }
        if (index < 0 || index >= StoryEventCount)
        {
            Debug.LogWarning("[PhaseManager] 開發者跳到故事：編號 " + index + " 超出範圍（0～" + (StoryEventCount - 1) + "）。", this);
            return;
        }

        DevJumpTarget target = index == 0 ? DevJumpTarget.Story1
            : index == 1 ? DevJumpTarget.Story2
            : DevJumpTarget.Story3;
        gameManager.DevReloadToJump(target);
    }

    private void HandleOpeningFinished(OpeningRoute route)
    {
        // 路線 A（接受香菸）由 RouteManager 重新載入場景；路線 B 開場結束 → 新手教學
        if (route == OpeningRoute.RefuseSmoke)
        {
            BeginTutorialPhase();
        }
    }

    private void HandleProgressChanged(float progress)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return;
        }

        // 一律用整數判斷，避免小數誤差
        int units = gameManager.PurificationUnits;
        CheckMilestones(units);

        if (_currentPhase == GamePhase.Phase1 && units >= _phase1TargetUnits)
        {
            EnterPhase2();
        }
        else if (_currentPhase == GamePhase.Phase3 && gameManager.IsBossDefeated && units >= GameManager.PurificationMax)
        {
            EnterEnding();
        }
    }

    private void CheckMilestones(int units)
    {
        for (int i = 0; i < MilestonePercents.Length; i++)
        {
            if (_milestoneReached[i] || units < MilestonePercents[i] * 10)
            {
                continue;
            }

            _milestoneReached[i] = true;
            Debug.Log("[PhaseManager] 淨化里程碑：" + MilestonePercents[i] + "%", this);
            OnPurificationMilestone?.Invoke(MilestonePercents[i]);
        }
    }

    private void EnterPhase2()
    {
        SetPhase(GamePhase.Phase2);
        TaskHint.SetTask(PhaseHintSource, _phase2Hint);
        RequestStoryEvent(0);
    }

    private void RequestStoryEvent(int index)
    {
        _currentEventIndex = index;
        _eventStage = EventStage.Requested;
        Debug.Log("[PhaseManager] 請求故事事件 " + index + "（NPC 跑來求救）。", this);
        OnStoryStateChanged?.Invoke(index, StoryState.Requested);
        OnStoryEventRequested?.Invoke(index);
    }

    private void StartEventGap(int gapIndex)
    {
        _isInEventGap = true;
        _eventGapIndex = gapIndex;
        _eventGapRemaining = _storyGapSeconds;
        Debug.Log("[PhaseManager] 空檔 " + gapIndex + " 開始（" + _storyGapSeconds + " 秒，空檔菸怪清完提前結束）。", this);
        OnEventGapStarted?.Invoke(gapIndex);
    }

    private void EndEventGap()
    {
        int gapIndex = _eventGapIndex;
        _isInEventGap = false;
        _eventGapIndex = -1;
        _eventGapRemaining = 0f;
        Debug.Log("[PhaseManager] 空檔 " + gapIndex + " 結束。", this);
        OnEventGapEnded?.Invoke(gapIndex);
        RequestStoryEvent(gapIndex + 1);
    }

    /// <summary>
    /// 【B 的 SmokeMonsterSpawner 呼叫】這段空檔生成的菸怪全部被打倒時：提早結束空檔，立刻讓下一位 NPC 求救。
    /// 空檔以外呼叫會被忽略（例如空檔結束後才回頭打掉留在街上的空檔菸怪）。
    /// </summary>
    public void NotifyEventGapMonstersCleared()
    {
        if (!_isInEventGap)
        {
            return;
        }
        Debug.Log("[PhaseManager] 空檔菸怪已全數消滅，提早觸發下一個 NPC 故事事件。", this);
        EndEventGap();
    }

    /// <summary>A25：拒絕中、遊戲進行中、沒有中斷時，累加拒絕持續秒數（和暴露值的停止條件一致）。</summary>
    private void UpdateRefusalElapsed()
    {
        if (!_isHelpRefused)
        {
            return;
        }

        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || gameManager.State != GameState.Playing || gameManager.IsTimerPaused)
        {
            return;
        }

        _refusalElapsed += Time.deltaTime;
    }

    private void SetHelpRefused(bool refused)
    {
        if (_isHelpRefused == refused)
        {
            return;
        }

        _isHelpRefused = refused;

        // 【A15／A25】拒絕開始：整張地圖的菸怪無法消除（煙霧半徑不擴大）；結束：全部恢復可以消除。
        // 全城暴露值上升由 ExposureSystem 讀 IsHelpRefused 處理。
        SmokeSource.SetRefusalState(refused);

        // A25：拒絕持續秒數（開發者工具用）。開始時從 0 算，結束時歸零；再拒絕一次不會走到這裡，所以不重算
        _refusalElapsed = 0f;

        if (!refused)
        {
            // 接下任務：還沒顯示的警告不用再顯示
            _isWaitingRefusalLine = false;
            _fallbackLineRemaining = -1f;
        }

        OnHelpRefusedChanged?.Invoke(refused);

        if (refused)
        {
            StartRefusalLines();
        }
    }

    /// <summary>
    /// 【B 的跟隨 NPC 呼叫】拒絕台詞講完了 → 顯示警告文字。只在拒絕中、正在等台詞時有效。
    /// </summary>
    public void NotifyRefusalNpcLineFinished()
    {
        if (!_isHelpRefused || !_isWaitingRefusalLine)
        {
            Debug.LogWarning("[PhaseManager] 現在沒有在等拒絕台詞，NotifyRefusalNpcLineFinished 已忽略。", this);
            return;
        }
        ShowRefusalWarning();
    }

    /// <summary>A15：拒絕當下（含再拒絕一次）→ NPC 台詞；沒有人監聽時用 Toast 代替，幾秒後顯示警告。</summary>
    private void StartRefusalLines()
    {
        _isWaitingRefusalLine = true;
        _fallbackLineRemaining = -1f;
        Debug.Log("[PhaseManager] 拒絕台詞：" + _refusalNpcLine, this);

        if (OnRefusalNpcLine != null)
        {
            OnRefusalNpcLine.Invoke(_currentEventIndex, _refusalNpcLine);
        }
        else
        {
            TaskHint.ShowToast(_refusalNpcLine, _fallbackNpcLineSeconds);
            _fallbackLineRemaining = Mathf.Max(0.01f, _fallbackNpcLineSeconds);
        }
    }

    /// <summary>A15：顯示拒絕的警告文字（Toast）。</summary>
    private void ShowRefusalWarning()
    {
        _isWaitingRefusalLine = false;
        _fallbackLineRemaining = -1f;
        Debug.Log("[PhaseManager] 拒絕警告：" + _refusalWarning, this);
        TaskHint.ShowToast(_refusalWarning, _refusalWarningSeconds);
    }

    private void GrantTreasureMap()
    {
        if (_hasTreasureMap)
        {
            return;
        }

        _hasTreasureMap = true;
        TaskHint.SetTask(PhaseHintSource, _treasureStageHint);
        Debug.Log("[PhaseManager] 拿到藏寶圖。", this);
        OnTreasureMapObtained?.Invoke();
    }

    /// <summary>
    /// 進入第三階段的共用流程（寶箱、開發者跳關；A19 重新挑戰）。
    /// isRetry = true（【A19】從第三階段重新挑戰時傳入）：照樣播登場動畫，但玩家可以按左鍵跳過。
    /// </summary>
    private void StartPhase3(bool isRetry = false)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return;
        }

        // 教學與三個事件都視為已完成（先記下原本的狀態，等一下對有改變的故事觸發 OnStoryStateChanged）
        StoryState[] statesBefore = new StoryState[StoryEventCount];
        for (int i = 0; i < StoryEventCount; i++)
        {
            statesBefore[i] = GetStoryState(i);
        }

        _isInEventGap = false;
        _eventGapIndex = -1;
        _eventGapRemaining = 0f;
        if (_isHelpRefused)
        {
            SetHelpRefused(false);
        }
        _currentEventIndex = StoryEventCount - 1;
        _eventStage = EventStage.Completed;
        _hasTreasureMap = true;
        for (int i = 0; i < StoryEventCount; i++)
        {
            if (statesBefore[i] != StoryState.Completed)
            {
                OnStoryStateChanged?.Invoke(i, StoryState.Completed);
            }
        }

        // 淨化 60% 並鎖住（會觸發 60% 里程碑）
        gameManager.LockPurificationForPhase3();

        // 第一次進入第三階段時存下快照（已經有就不覆蓋）
        Phase3Checkpoint.SaveFirstEntry(CaptureSnapshot(gameManager));

        TaskHint.ClearTask(PhaseHintSource);

        // A16-2：吸菸 NPC 出現在街上（還不抽菸）。B16 之後可以在登場演出中移動他們
        for (int i = 0; i < SmokerNPC.All.Count; i++)
        {
            SmokerNPC.All[i].Appear();
        }

        SetPhase(GamePhase.Phase3);

        _bossFlowStage = BossFlowStage.Intro;
        _wasBossIntroSkipped = false;
        _isBossIntroSkippable = false;
        BossController boss = BossController.Instance;
        if (boss != null)
        {
            boss.BeginIntro();
        }
        else
        {
            Debug.LogWarning("[PhaseManager] 場景裡沒有 BossController（Boss.prefab），BOSS 戰無法進行。", this);
        }

        // 沒有人播登場演出（B16 還沒接）→ 直接開戰。B 監聽後就會改成等 NotifyBossIntroFinished()
        if (OnBossIntroRequested == null)
        {
            Debug.Log("[PhaseManager] （BOSS 登場動畫 B16 尚未接上，已跳過）", this);
            StartBossFight();
            return;
        }

        // A27：重新挑戰時可以按左鍵跳過登場（第一次進入不能跳過）
        if (isRetry)
        {
            _isBossIntroSkippable = true;
            SetSkipHintShown(true);
        }
        OnBossIntroRequested.Invoke();
    }

    /// <summary>
    /// （A27）重新挑戰的登場中：玩家按左鍵 → 跳過登場、直接開戰。
    /// 另外負責在下一幀放開「跳過那一下」的操作鎖。
    /// </summary>
    private void UpdateBossIntroSkip()
    {
        if (_isSkipLockHeld && Time.frameCount > _skipLockFrame)
        {
            _isSkipLockHeld = false;
            SetSkipControlLock(false);
        }

        if (!IsBossIntroSkippable)
        {
            return;
        }

        // 暫停選單開著時不能跳過（登場動畫本身的「暫停計時」不影響）
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || gameManager.State != GameState.Playing)
        {
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Debug.Log("[PhaseManager] 玩家按左鍵跳過 BOSS 登場動畫。", this);
        _wasBossIntroSkipped = true;

        // 鎖住操作一幀：B 放開 "Cutscene" 鎖後，同一幀的這一下左鍵不會變成攻擊
        _isSkipLockHeld = true;
        _skipLockFrame = Time.frameCount;
        SetSkipControlLock(true);

        OnBossIntroSkipped?.Invoke();
        StartBossFight();
    }

    /// <summary>（A27）顯示／隱藏「按左鍵跳過」。C 還沒接上時，顯示改用 Toast 暫代。</summary>
    private void SetSkipHintShown(bool shown)
    {
        if (_isSkipHintShown == shown)
        {
            return;
        }
        _isSkipHintShown = shown;

        if (OnBossIntroSkipHintChanged == null)
        {
            if (shown)
            {
                Debug.Log("[PhaseManager] （跳過提示 UI 尚未接上，暫時用 Toast 顯示「" + _bossIntroSkipHint + "」）", this);
                TaskHint.ShowToast(_bossIntroSkipHint, _bossIntroSkipToastSeconds);
            }
            return;
        }
        OnBossIntroSkipHintChanged.Invoke(shown);
    }

    private void SetSkipControlLock(bool locked)
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            player.SetControlLock(BossIntroSkipLockKey, locked);
        }
    }

    /// <summary>
    /// BOSS 戰正式開始（登場動畫結束、被跳過、沒有登場動畫、開發者按鍵）：
    /// OnBossFightStarted → BossController.StartFight() → 吸菸 NPC 開始抽菸（A16-2）。每場只會執行一次。
    /// </summary>
    private void StartBossFight()
    {
        if (_bossFlowStage == BossFlowStage.Fight)
        {
            Debug.LogWarning("[PhaseManager] BOSS 戰已經開始了，不會再開始一次。", this);
            return;
        }

        _bossFlowStage = BossFlowStage.Fight;
        _isBossIntroSkippable = false;
        SetSkipHintShown(false);
        Debug.Log("[PhaseManager] BOSS 戰開始。", this);
        OnBossFightStarted?.Invoke();

        if (BossController.Instance != null)
        {
            BossController.Instance.StartFight();
        }

        if (SmokerNPC.All.Count == 0)
        {
            Debug.LogWarning("[PhaseManager] 場景裡沒有吸菸 NPC（SmokerNPC），BOSS 不會進入最終局面（可以用開發者按鍵 L 模擬）。", this);
        }
        for (int i = 0; i < SmokerNPC.All.Count; i++)
        {
            SmokerNPC.All[i].BeginSmoking();
        }
    }

    private Phase3Snapshot CaptureSnapshot(GameManager gameManager)
    {
        PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
        Phase3Snapshot snapshot = new Phase3Snapshot
        {
            Hp = playerHealth != null ? playerHealth.CurrentHp : 100f,
            ElapsedAtEntry = gameManager.ElapsedTime,
            IsDefault = false,
            ItemsCaptured = false,
        };

        // 記下 C 的背包內容（三種都記，0 個也記）。場景沒有背包時 ItemsCaptured 保持 false
        Inventory inventory = Inventory.Instance;
        if (inventory == null)
        {
            Debug.LogWarning("[PhaseManager] 場景裡沒有背包（InventoryUI），第三階段快照沒有記下道具。", this);
            return snapshot;
        }

        ItemType[] types = { ItemType.NicotinePatch, ItemType.NicotineGum, ItemType.NicotineSpray };
        foreach (ItemType type in types)
        {
            snapshot.Items.Add(new ItemStack(type, inventory.GetCount(type)));
        }
        snapshot.ItemsCaptured = true;
        return snapshot;
    }

    private void EnterEnding()
    {
        if (_currentPhase == GamePhase.Ending)
        {
            return;
        }

        SetPhase(GamePhase.Ending);

        // 沒有人播結局動畫（B17 還沒接）→ 直接勝利結算。B17 監聽後就會改成等 NotifyEndingFinished()
        if (OnEndingRequested == null)
        {
            Debug.Log("[PhaseManager] 沒有結局動畫（沒有人監聽 OnEndingRequested），直接勝利結算。", this);
            if (GameManager.Instance != null)
            {
                GameManager.Instance.FinishWithVictory();
            }
            return;
        }
        OnEndingRequested.Invoke();
    }

    private bool IsCurrentEvent(int index, string caller)
    {
        if (_currentPhase != GamePhase.Phase2)
        {
            Debug.LogWarning("[PhaseManager] 不在第二階段（目前 " + _currentPhase + "），" + caller + "(" + index + ") 已忽略。", this);
            return false;
        }
        if (_isInEventGap)
        {
            Debug.LogWarning("[PhaseManager] 空檔中，" + caller + "(" + index + ") 已忽略。", this);
            return false;
        }
        if (index != _currentEventIndex)
        {
            Debug.LogWarning("[PhaseManager] 目前是事件 " + _currentEventIndex + "，" + caller + "(" + index + ") 已忽略。", this);
            return false;
        }
        return true;
    }

    private void SetPhase(GamePhase phase)
    {
        if (_currentPhase == phase)
        {
            return;
        }

        _currentPhase = phase;
        Debug.Log("[PhaseManager] 階段：" + phase, this);
        OnPhaseChanged?.Invoke(phase);
    }

    /// <summary>
    /// （A24）檢查淨化值總和：第一階段 5 隻 + 空檔 2 段 × 2 隻 + 故事完成 3 段 + 故事三菸怪 3 隻，必須剛好 600（60%）。
    /// 各類菸怪的數值在 GameManager 的 Inspector。
    /// </summary>
    private void CheckUnitsTotal()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return;
        }

        const int phase1MonsterCount = 5;
        int gapCount = StoryEventCount - 1;
        int total = gameManager.GetMonsterUnits(MonsterGroup.Phase1) * phase1MonsterCount
                    + gameManager.GetMonsterUnits(MonsterGroup.EventGap) * _gapMonstersPerGap * gapCount
                    + _storyCompletedUnits * StoryEventCount
                    + gameManager.GetMonsterUnits(MonsterGroup.StoryEvent) * _storyMonsterCount;
        if (total != GameManager.Phase3PurificationUnits)
        {
            Debug.LogWarning("[PhaseManager] 第一、二階段的淨化值總和是 " + total
                             + "，不是 600（60%）。寶箱可能永遠打不開，請檢查 GameManager 與 PhaseManager 的 Inspector 淨化值。", this);
        }
    }

    private void OnValidate()
    {
        _phase1TargetUnits = Mathf.Max(0, _phase1TargetUnits);
        _storyGapSeconds = Mathf.Max(0f, _storyGapSeconds);
        _storyCompletedUnits = Mathf.Max(0, _storyCompletedUnits);
        _storyMonsterCount = Mathf.Max(0, _storyMonsterCount);
        _gapMonstersPerGap = Mathf.Max(0, _gapMonstersPerGap);
        _refusalWarningSeconds = Mathf.Max(0.5f, _refusalWarningSeconds);
        _fallbackNpcLineSeconds = Mathf.Max(0.5f, _fallbackNpcLineSeconds);
        if (string.IsNullOrEmpty(_phase1Hint) || string.IsNullOrEmpty(_phase2Hint)
            || string.IsNullOrEmpty(_refusalNpcLine) || string.IsNullOrEmpty(_refusalWarning)
            || string.IsNullOrEmpty(_treasureStageHint))
        {
            Debug.LogWarning("[PhaseManager] 有任務提示文字是空的。", this);
        }
    }
}
