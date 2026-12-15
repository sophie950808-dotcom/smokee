using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// 管理整局遊戲：狀態、用時、淨化進度、暫停與結算。
/// 場景裡只有一個，放在 GameScene，用 GameManager.Instance 取得。
/// 規格見 docs/INTERFACES.md 第 3 節（v3.1，A11 更新）。
/// - 沒有倒數；唯一的失敗條件是 HP 歸零（新手教學期間除外，由 TutorialManager 處理）。
/// - 用時：新手教學開始時開始跑，第一階段開始時（ResetRunForPhase1）歸零重算；BOSS 被打倒時停止。
/// - 第三階段：淨化進度固定 600（60%），菸怪等任何來源都不能改變；BOSS 被打倒（NotifyBossDefeated）才變成 1000。
/// </summary>
public class GameManager : MonoBehaviour
{
    /// <summary>開發者模式下，沒有 RouteManager 時進入場景要從哪裡開始。</summary>
    public enum DevAutoStartMode
    {
        /// <summary>不自動開始。</summary>
        Off,
        /// <summary>直接開始新手教學。</summary>
        Tutorial,
        /// <summary>直接從第一階段開始（跳過教學）。</summary>
        Phase1
    }

    /// <summary>場景中唯一的 GameManager。</summary>
    public static GameManager Instance { get; private set; }

    /// <summary>淨化進度的滿分（內部整數，1000 = 100%）。</summary>
    public const int PurificationMax = 1000;

    /// <summary>進入第三階段時的淨化進度（60%）。整場 BOSS 戰都停在這個值。</summary>
    public const int Phase3PurificationUnits = 600;

    private const string BossDefeatedTimerKey = "BossDefeated";

    [Header("場景")]
    [Tooltip("「返回主選單」要載入的場景名稱（要加進 Build Settings）")]
    [SerializeField] private string _mainMenuSceneName = "MainMenu";

    [Header("玩家引用（留空會自動在場景裡找）")]
    [Tooltip("玩家控制。遊戲結束時用來停止操作、解鎖滑鼠")]
    [SerializeField] private PlayerController _playerController;

    [Tooltip("玩家血量。HP 歸零時判定失敗，結算時讀取 HP")]
    [SerializeField] private PlayerHealth _playerHealth;

    [Tooltip("暴露值系統。結算時讀取待在煙霧裡的秒數")]
    [SerializeField] private ExposureSystem _exposureSystem;

    [Header("中斷狀態防呆（A23）")]
    [Tooltip("同一個中斷 key 持續超過幾秒，就在 Console 印出警告（可能是忘記解除）。Esc 暫停的時間不算。0 = 不檢查")]
    [SerializeField] private float _stuckInterruptWarningSeconds = 60f;

    [Tooltip("這些 key 本來就會持續很久，不檢查是否超時（例如打倒 BOSS 後的 BossDefeated）")]
    [SerializeField] private string[] _stuckWarningIgnoredKeys = { BossDefeatedTimerKey };

    [Header("菸怪淨化值（A24 類別制，整數，1000 = 100%）")]
    [Tooltip("教學菸怪每隻的淨化值（不計入，0）。沒有設定類別的菸怪也算這一類")]
    [SerializeField] private int _tutorialMonsterUnits = 0;

    [Tooltip("第一階段 5 隻菸怪，每隻的淨化值（4% = 40，共 200）")]
    [SerializeField] private int _phase1MonsterUnits = 40;

    [Tooltip("故事之間空檔的菸怪，每隻的淨化值（2.5% = 25；兩段空檔各 2 隻，共 100）")]
    [SerializeField] private int _eventGapMonsterUnits = 25;

    [Tooltip("故事地點的菸怪（3.0 只有故事三阿公身旁 3 隻），每隻的淨化值（0）")]
    [SerializeField] private int _storyMonsterUnits = 0;

    [Tooltip("拒絕幫忙期間補生成的菸怪，每隻的淨化值（0；本來也打不掉）")]
    [SerializeField] private int _refusalMonsterUnits = 0;

    [Header("結算評分（A18）")]
    [Tooltip("權重、用時分、等第門檻、頭銜的設定檔（Create → Smokee → Score Settings）。留空 = 使用企劃書 3.0 的預設值")]
    [SerializeField] private ScoreSettings _scoreSettings;

    [Header("開發者模式（A30：正式版也可以勾，要按 Ctrl+Shift+F12 解鎖才會生效）")]
    [Tooltip("勾選後 DevOverlay（狀態面板）與 DevHotkeys 才會生效。" +
             "A30：Editor 與 Development Build 直接生效；正式版（沒勾 Development Build）要先按 Ctrl+Shift+F12 解鎖，避免一般玩家誤按")]
    [SerializeField] private bool _devMode = false;

    [Tooltip("開發者模式下，進入場景就自動開始：Tutorial = 從新手教學開始；Phase1 = 跳過教學直接從第一階段開始。" +
             "場景裡有 RouteManager 時會被忽略（請用 F6、F7 跑開場）")]
    [SerializeField] private DevAutoStartMode _devAutoStart = DevAutoStartMode.Off;

    private GameState _state = GameState.Opening;
    private GameState _stateBeforePause = GameState.Opening;
    private float _elapsedTime;
    private int _purificationUnits;
    private bool _purificationLocked;
    private bool _bossDefeated;
    private float _victoryHp;
    private bool _gameEnded;
    private bool _canRetryFromPhase3;
    private ScoreResult _lastResult;
    // A23：中斷 key → 開始中斷的時間（Time.time，Esc 暫停時不前進）。中斷與「暫停計時」共用這一份
    private readonly Dictionary<string, float> _interruptStartTimes = new Dictionary<string, float>();
    // A23：已經印過「超時」警告的 key（每次中斷只警告一次；解除後清掉）
    private readonly HashSet<string> _stuckWarnedKeys = new HashSet<string>();

    /// <summary>目前遊戲狀態。</summary>
    public GameState State => _state;

    /// <summary>
    /// 【即將移除】舊的剩餘秒數。v3.1 取消倒數；C10 改讀 ElapsedTime 之前，暫時回傳「用時」，
    /// 讓舊 HUD 顯示往上數的時間。C10 完成後刪除。
    /// </summary>
    [Obsolete("v3.1 取消倒數，請改讀 ElapsedTime（用時）。目前暫時回傳用時，C10 改完後刪除。")]
    public float RemainingTime => _elapsedTime;

    /// <summary>用時（秒）。暫停選單、「暫停計時」期間不增加；BOSS 被打倒後停止。HUD 每幀直接讀取。</summary>
    public float ElapsedTime => _elapsedTime;

    /// <summary>目前有沒有任何系統申請「暫停計時」（對話、過場、傳送、視窗）。</summary>
    public bool IsTimerPaused => _interruptStartTimes.Count > 0;

    /// <summary>【開發者工具用】目前申請「暫停計時」的所有 key。</summary>
    public IReadOnlyCollection<string> TimerPauseKeys => _interruptStartTimes.Keys;

    /// <summary>
    /// （3.0 名稱）目前是不是「中斷狀態」（對話、小遊戲、道具取得畫面、過場、傳送…）。
    /// 和 IsTimerPaused 是同一件事：中斷中用時、暴露值、HP、空檔倒數都不變。
    /// </summary>
    public bool IsInterrupted => IsTimerPaused;

    /// <summary>（3.0 名稱）【開發者工具用】目前申請中斷的所有 key。和 TimerPauseKeys 相同。</summary>
    public IReadOnlyCollection<string> InterruptKeys => _interruptStartTimes.Keys;

    /// <summary>淨化進度（整數 0–1000）。寶箱等判斷一律用這個。</summary>
    public int PurificationUnits => _purificationUnits;

    /// <summary>淨化進度 0–100，給 UI 顯示（= PurificationUnits ÷ 10）。</summary>
    public float PurificationProgress => _purificationUnits / 10f;

    /// <summary>淨化進度是否被鎖住（第三階段、結局）：鎖住時 AddPurification 沒有作用。</summary>
    public bool IsPurificationLocked => _purificationLocked;

    /// <summary>BOSS 是否已被打倒（NotifyBossDefeated 呼叫過）。</summary>
    public bool IsBossDefeated => _bossDefeated;

    /// <summary>上一局的結算結果，遊戲結束後才有值。</summary>
    public ScoreResult LastResult => _lastResult;

    /// <summary>
    /// 結算時是否可以「從第三階段重新挑戰」：失敗、而且結束時在第三階段才是 true（A18）。
    /// 遊戲還沒結束時是 false。和 LastResult.CanRetryFromPhase3 相同。
    /// 為 true 時 C 的結算畫面顯示「從第三階段重新挑戰」，按下呼叫 RetryFromPhase3()（A19）。
    /// </summary>
    public bool CanRetryFromPhase3 => _canRetryFromPhase3;

    /// <summary>
    /// 【只給開發者工具用，B、C 不要使用】開發者工具現在能不能用：
    /// Inspector 勾了 devMode，而且（在 Editor、Development Build，或正式版已經按 Ctrl+Shift+F12 解鎖）（A30）。
    /// </summary>
    public bool DevMode => _devMode && (Debug.isDebugBuild || s_devUnlocked);

    /// <summary>【只給開發者工具用】（A30）Inspector 有沒有勾 devMode（不管有沒有解鎖）。DevHotkeys 用來判斷能不能解鎖。</summary>
    public bool IsDevModeChecked => _devMode;

    /// <summary>【只給開發者工具用】（A30）正式版的開發者工具是否已經解鎖（重新載入場景後還在，按 Play／重開遊戲會清掉）。</summary>
    public static bool IsDevUnlocked => s_devUnlocked;

    // A30：正式版按 Ctrl+Shift+F12 解鎖（static：重新載入場景、跳關後還在）
    private static bool s_devUnlocked;

    /// <summary>淨化進度改變時觸發。參數：目前進度 0–100。</summary>
    public event Action<float> OnProgressChanged;

    /// <summary>遊戲進入 Playing 時觸發：新手教學開始（HP、用時開始跑）。</summary>
    public event Action OnRoundStarted;

    /// <summary>暫停選單開關時觸發。參數：是否暫停。</summary>
    public event Action<bool> OnPauseChanged;

    /// <summary>「暫停計時」狀態改變時觸發。參數：是否暫停計時中。</summary>
    public event Action<bool> OnTimerPausedChanged;

    /// <summary>（3.0 名稱）中斷狀態改變時觸發。參數：是否中斷中。和 OnTimerPausedChanged 同時觸發。</summary>
    public event Action<bool> OnInterruptChanged;

    /// <summary>
    /// 淨化進度「真的增加」時觸發（被上限擋掉、第三階段鎖住時不觸發）。
    /// 參數：實際增加的單位（1000 = 100%）、來源。C 的淨化飄字監聽。
    /// </summary>
    public event Action<int, PurificationSource> OnPurificationAdded;

    /// <summary>新手教學結束、第一階段開始時觸發：用時歸零、HP 補滿、暴露值與淨化歸零。</summary>
    public event Action OnRunReset;

    /// <summary>
    /// （A19）已經從第三階段起點開始時觸發（重新挑戰、開發者一開場就跳到第三階段）：
    /// 場景已重新載入，HP 與道具已還原成快照、用時已接續、玩家已放到起點；緊接著 PhaseManager 進入第三階段（BOSS 登場）。
    /// C 的 UI 收到時隱藏快捷欄、BOSS 血條、清空提示排隊。詳見 docs/INTERFACES.md「第三階段起點」。
    /// </summary>
    public event Action OnPhase3Retry;

    /// <summary>勝利或失敗結算時觸發（每局只觸發一次）。</summary>
    public event Action<ScoreResult> OnGameEnded;

    /// <summary>
    /// 每次進入 Play 時先清掉 static 的 Instance。
    /// 保險用：就算專案關閉 Domain Reload，也不會留下上一次 Play 的舊值。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        s_devUnlocked = false;
    }

    /// <summary>
    /// 【只給 A 的 DevHotkeys】（A30）正式版解鎖開發者工具（Ctrl+Shift+F12）。只有 Inspector 勾了 devMode 時有效；
    /// Editor 與 Development Build 本來就能用，不需要解鎖。
    /// </summary>
    public void DevUnlock()
    {
        if (!_devMode || s_devUnlocked)
        {
            return;
        }
        s_devUnlocked = true;
        Debug.Log("[GameManager] 開發者工具已解鎖（正式版）。", this);
        TaskHint.ShowToast("開發者工具已開啟", 2f);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[GameManager] 場景中有超過一個 GameManager，請只保留一個。", this);
            return;
        }
        Instance = this;

        // 上一局暫停中重新載入場景時，timeScale 可能還是 0，這裡重設
        Time.timeScale = 1f;
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        if (_playerController == null)
        {
            _playerController = FindFirstObjectByType<PlayerController>();
        }
        if (_playerHealth == null)
        {
            _playerHealth = FindFirstObjectByType<PlayerHealth>();
        }
        if (_exposureSystem == null)
        {
            _exposureSystem = FindFirstObjectByType<ExposureSystem>();
        }

        if (_playerHealth != null)
        {
            _playerHealth.OnDied += HandlePlayerDied;
        }
        else
        {
            Debug.LogWarning("[GameManager] 找不到 PlayerHealth：HP 歸零不會判定失敗，結算時 HP 以 100 計算。", this);
        }

        if (Phase3Checkpoint.IsRetryPending)
        {
            // A19：這次要從第三階段起點開始，由 PhaseManager 處理，不跑開發者自動開始
            if (_devMode && _devAutoStart != DevAutoStartMode.Off)
            {
                Debug.Log("[GameManager] 從第三階段起點開始，已忽略 devAutoStart。", this);
            }
        }
        else if (DevMode && _devAutoStart != DevAutoStartMode.Off)
        {
            // 所有 Awake 都比 Start 早執行，所以這裡 RouteManager.Instance 已經設定好了
            if (RouteManager.Instance != null)
            {
                Debug.Log("[GameManager] 場景裡有 RouteManager，已忽略 devAutoStart（請用 F6、F7 跑開場）。", this);
            }
            else
            {
                // 等一個 frame，讓所有物件的 Start 都跑完（PhaseManager、B、C 的監聽都接好）再開始
                StartCoroutine(DevAutoStartNextFrame());
            }
        }
    }

    private void OnDestroy()
    {
        if (_playerHealth != null)
        {
            _playerHealth.OnDied -= HandlePlayerDied;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (Instance != this)
        {
            return;
        }

        HandleEscapeKey();

        if (_state == GameState.Playing && !IsTimerPaused)
        {
            // A28：用真實時間計時，頓幀（timeScale 暫時變小）不會讓用時少算；
            // 暫停時狀態不是 Playing，本來就不會累加。上限 maximumDeltaTime，避免載入卡頓時一次跳太多
            _elapsedTime += Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
        }

        CheckStuckInterrupts();
    }

    /// <summary>
    /// 申請或取消「暫停計時」。每個系統用自己的 key，例如 ("Dialogue", true)、("Teleport", true)；
    /// 所有 key 都放開才繼續計時，不會互相覆蓋。暫停計時期間暴露值、HP、空檔倒數也不會變。
    /// 同一個 key 重複申請不會重設開始時間；解除一個沒有申請過的 key 會在 Console 印警告（不會報錯）。
    /// </summary>
    public void SetTimerPaused(string key, bool paused)
    {
        if (string.IsNullOrEmpty(key))
        {
            Debug.LogWarning("[GameManager] SetInterrupted／SetTimerPaused 的 key 是空的，已忽略。", this);
            return;
        }

        bool wasPaused = IsTimerPaused;
        if (paused)
        {
            if (!_interruptStartTimes.ContainsKey(key))
            {
                _interruptStartTimes.Add(key, Time.time);
            }
        }
        else
        {
            if (!_interruptStartTimes.Remove(key))
            {
                Debug.LogWarning("[GameManager] 要解除的中斷 key「" + key + "」沒有在中斷清單裡（可能重複解除，或 key 打錯）。", this);
            }
            _stuckWarnedKeys.Remove(key);
        }

        if (wasPaused != IsTimerPaused)
        {
            OnTimerPausedChanged?.Invoke(IsTimerPaused);
            OnInterruptChanged?.Invoke(IsTimerPaused);
        }
    }

    /// <summary>
    /// （3.0 名稱）申請或取消「中斷狀態」。每個系統用自己的 key，所有 key 都放開才結束中斷。
    /// 和 SetTimerPaused 完全相同（舊名稱保留，兩個都可以用）。
    /// </summary>
    public void SetInterrupted(string key, bool interrupted)
    {
        SetTimerPaused(key, interrupted);
    }

    /// <summary>
    /// 【開發者工具用】某個中斷 key 已經持續幾秒（Esc 暫停的時間不算）。這個 key 沒有在中斷時回傳 0。
    /// </summary>
    public float GetInterruptDuration(string key)
    {
        if (string.IsNullOrEmpty(key) || !_interruptStartTimes.TryGetValue(key, out float startTime))
        {
            return 0f;
        }
        return Time.time - startTime;
    }

    /// <summary>
    /// A23 防呆：同一個 key 中斷超過 _stuckInterruptWarningSeconds 秒就印一次警告（可能忘記解除）。
    /// 遊戲結束後、或 key 在「不檢查」清單裡時不檢查。
    /// </summary>
    private void CheckStuckInterrupts()
    {
        if (_stuckInterruptWarningSeconds <= 0f || _state == GameState.Ended || _interruptStartTimes.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<string, float> pair in _interruptStartTimes)
        {
            if (_stuckWarnedKeys.Contains(pair.Key) || IsStuckWarningIgnored(pair.Key))
            {
                continue;
            }

            float duration = Time.time - pair.Value;
            if (duration > _stuckInterruptWarningSeconds)
            {
                _stuckWarnedKeys.Add(pair.Key);
                Debug.LogWarning("[GameManager] 中斷 key「" + pair.Key + "」已經持續 " + duration.ToString("F0")
                                 + " 秒還沒解除，用時和暴露值都停住了。請確認申請的系統有沒有忘記呼叫 SetInterrupted(\""
                                 + pair.Key + "\", false)。", this);
            }
        }
    }

    private bool IsStuckWarningIgnored(string key)
    {
        if (_stuckWarningIgnoredKeys == null)
        {
            return false;
        }
        for (int i = 0; i < _stuckWarningIgnoredKeys.Length; i++)
        {
            if (_stuckWarningIgnoredKeys[i] == key)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 【只給 PhaseManager 使用】新手教學開始：進入 Playing，HP 與用時開始計算。只在 Opening 狀態有效。
    /// </summary>
    public void BeginRun()
    {
        if (_state != GameState.Opening)
        {
            Debug.LogWarning("[GameManager] 只有在 Opening 狀態才能開始，目前是 " + _state + "。", this);
            return;
        }

        _state = GameState.Playing;
        _elapsedTime = 0f;
        _purificationUnits = 0;
        Time.timeScale = 1f;
        OnProgressChanged?.Invoke(PurificationProgress);
        OnRoundStarted?.Invoke();
    }

    /// <summary>
    /// 【只給 PhaseManager 使用】新手教學結束、第一階段開始：用時歸零、HP 補滿、暴露值與淨化歸零，觸發 OnRunReset。
    /// </summary>
    public void ResetRunForPhase1()
    {
        if (_state != GameState.Playing)
        {
            Debug.LogWarning("[GameManager] ResetRunForPhase1 只在 Playing 時有效，目前是 " + _state + "。", this);
            return;
        }

        _elapsedTime = 0f;
        if (_playerHealth != null)
        {
            _playerHealth.ResetHp(_playerHealth.MaxHp);
        }
        if (_exposureSystem != null)
        {
            _exposureSystem.ResetExposure();
        }

        _purificationUnits = 0;
        OnProgressChanged?.Invoke(PurificationProgress);
        OnRunReset?.Invoke();
    }

    /// <summary>
    /// 增加淨化進度（整數，1000 = 100%），來源算菸怪（Monster）。菸怪被擊敗請改用 AddMonsterPurification(類別)（A24）。
    /// 結果限制在 0–1000。只在遊戲進行中（Playing）有效；第三階段（淨化鎖住）時沒有作用。
    /// 到 1000 不會直接勝利（勝利 = 打倒 BOSS → 結局動畫）。
    /// </summary>
    public void AddPurification(int units)
    {
        AddPurification(units, PurificationSource.Monster);
    }

    /// <summary>
    /// （3.0）增加淨化進度並註明來源（菸怪、故事完成、開發者）。規則同 AddPurification(int)；
    /// 真的增加時觸發 OnPurificationAdded。
    /// </summary>
    public void AddPurification(int units, PurificationSource source)
    {
        if (_state != GameState.Playing || units == 0)
        {
            return;
        }
        if (_purificationLocked)
        {
            Debug.Log("[GameManager] 第三階段淨化進度固定 60%，已忽略 AddPurification(" + units + ")。", this);
            return;
        }

        int before = _purificationUnits;
        SetPurificationUnits(_purificationUnits + units);
        NotifyPurificationAdded(_purificationUnits - before, source);
    }

    /// <summary>
    /// （A24 類別制）某一類菸怪每隻給多少淨化值（整數，1000 = 100%）。數值在 GameManager 的 Inspector 調整。
    /// 教學 0、第一階段 40、空檔 25、故事 0、拒絕補生成 0。
    /// </summary>
    public int GetMonsterUnits(MonsterGroup group)
    {
        switch (group)
        {
            case MonsterGroup.Tutorial:
                return _tutorialMonsterUnits;
            case MonsterGroup.Phase1:
                return _phase1MonsterUnits;
            case MonsterGroup.EventGap:
                return _eventGapMonsterUnits;
            case MonsterGroup.StoryEvent:
                return _storyMonsterUnits;
            case MonsterGroup.Refusal:
                return _refusalMonsterUnits;
            default:
                return 0;
        }
    }

    /// <summary>
    /// （A24 類別制）【B 的 SmokeMonster 被擊敗時呼叫】依菸怪的類別加淨化值（GetMonsterUnits）。
    /// 菸怪本身不帶點數，只告訴 GameManager「我是哪一類」。規則同 AddPurification（只在 Playing、沒鎖住時有效）。
    /// </summary>
    public void AddMonsterPurification(MonsterGroup group)
    {
        AddPurification(GetMonsterUnits(group), PurificationSource.Monster);
    }

    private void NotifyPurificationAdded(int added, PurificationSource source)
    {
        if (added > 0)
        {
            OnPurificationAdded?.Invoke(added, source);
        }
    }

    /// <summary>
    /// 【即將移除】增加淨化進度（0–100 的小數）。現在會換算成整數（× 10 四捨五入）後呼叫 AddPurification。
    /// </summary>
    [Obsolete("請改用 AddPurification(int)，1000 = 100%。B10 改完後 A 在 I3 刪除。")]
    public void AddPurificationProgress(float amount)
    {
        AddPurification(Mathf.RoundToInt(amount * 10f));
    }

    /// <summary>
    /// 【只給 PhaseManager 使用】進入第三階段：淨化進度設為 600（60%）並鎖住，之後任何來源都不能改變，
    /// 直到 NotifyBossDefeated。
    /// </summary>
    public void LockPurificationForPhase3()
    {
        if (_purificationLocked)
        {
            return;
        }

        SetPurificationUnits(Phase3PurificationUnits);
        _purificationLocked = true;
    }

    /// <summary>
    /// 【給 A14 的 BOSS 呼叫】BOSS 被打倒：淨化進度設為 1000（100%）、停止用時、記下這時的 HP（勝利的血量分用）。
    /// 之後 PhaseManager 會進入結局（OnEndingRequested），結局動畫播完才勝利結算。
    /// 只在第三階段（淨化已鎖住）、遊戲進行中有效，而且只有第一次呼叫有效。
    /// </summary>
    public void NotifyBossDefeated()
    {
        if (_state != GameState.Playing || _bossDefeated)
        {
            return;
        }
        if (!_purificationLocked)
        {
            Debug.LogWarning("[GameManager] 還沒進入第三階段，NotifyBossDefeated 已忽略。", this);
            return;
        }

        _bossDefeated = true;
        _victoryHp = _playerHealth != null ? _playerHealth.CurrentHp : 100f;

        // 用中斷狀態停止用時：結局動畫期間用時、HP、暴露值都不會再變（A23 改用 3.0 名稱）
        SetInterrupted(BossDefeatedTimerKey, true);

        _purificationUnits = PurificationMax;
        OnProgressChanged?.Invoke(PurificationProgress);
    }

    /// <summary>
    /// 暫停或繼續遊戲（Esc 暫停選單）。暫停時 Time.timeScale = 0。
    /// 可在 Opening、Playing 時暫停，繼續後回到暫停前的狀態；遊戲結束後無效。
    /// </summary>
    public void SetPaused(bool paused)
    {
        if (paused && (_state == GameState.Opening || _state == GameState.Playing))
        {
            _stateBeforePause = _state;
            _state = GameState.Paused;
            Time.timeScale = 0f;
            OnPauseChanged?.Invoke(true);
        }
        else if (!paused && _state == GameState.Paused)
        {
            _state = _stateBeforePause;
            Time.timeScale = 1f;
            OnPauseChanged?.Invoke(false);
        }
    }

    /// <summary>
    /// 重新開始：重新載入目前場景（GameScene），回到開場選擇。會清掉第三階段快照（重新開始一整局）。
    /// C 的暫停選單、結算畫面的「重新開始」按鈕呼叫。B、C 不要自己 LoadScene。
    /// </summary>
    public void RestartToOpening()
    {
        Phase3Checkpoint.Clear();
        ReloadActiveScene();
    }

    /// <summary>重新載入目前場景（重新開始、重新挑戰共用）。</summary>
    private void ReloadActiveScene()
    {
        Time.timeScale = 1f;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0)
        {
            SceneManager.LoadScene(scene.buildIndex);
            return;
        }

#if UNITY_EDITOR
        // 場景沒有加進 Build Settings（例如 TestScene_A）時，編輯器裡改用這個方法載入
        EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        Debug.LogError("[GameManager] " + scene.name + " 不在 Build Settings 裡，無法重新載入。", this);
#endif
    }

    /// <summary>
    /// 返回主選單：載入 MainMenu 場景。會清掉第三階段快照與「看過序章」紀錄。C 的暫停選單「返回主選單」按鈕呼叫。B、C 不要自己 LoadScene。
    /// </summary>
    public void ReturnToMainMenu()
    {
        Phase3Checkpoint.Clear();
        RouteManager.ClearPrologueSeen(); // 回主選單後再開始要重播序章
        Time.timeScale = 1f;
        SceneManager.LoadScene(_mainMenuSceneName);
    }

    /// <summary>
    /// 從第三階段重新挑戰（C 的結算畫面按鈕呼叫）：記下目前用時 → 重新載入 GameScene → 直接從第三階段起點開始
    /// （HP、道具還原成第一次進入第三階段時的快照；用時接續累計）。
    /// 只有遊戲已結束、而且 CanRetryFromPhase3 是 true（第三階段失敗）時有作用；其他情況只印 Log，什麼都不做。
    /// </summary>
    public void RetryFromPhase3()
    {
        if (_state != GameState.Ended || !_canRetryFromPhase3)
        {
            Debug.Log("[GameManager] 現在不能從第三階段重新挑戰（只有第三階段失敗後可以；狀態 " + _state
                      + "，CanRetryFromPhase3 " + _canRetryFromPhase3 + "），已忽略。", this);
            return;
        }
        if (!Phase3Checkpoint.RequestRetry(_elapsedTime))
        {
            return;
        }

        ReloadActiveScene();
    }

    /// <summary>
    /// 【只給開發者工具用，B、C 不要使用】一開場就跳到第三階段（F4／A19）：沒有快照時用預設快照
    /// （HP 100、三種道具各 1），重新載入場景後走和重新挑戰相同的起點流程（用時從 0 開始，不算重新挑戰次數）。
    /// 只在開發者模式、Opening 狀態有效。
    /// </summary>
    public void DevStartFromPhase3()
    {
        if (!DevMode || _state != GameState.Opening)
        {
            return;
        }

        Debug.Log("[GameManager] 開發者一開場就跳到第三階段（重新載入場景）。", this);
        Phase3Checkpoint.RequestDevStart();
        ReloadActiveScene();
    }

    /// <summary>
    /// 【只給 A 的 PhaseManager 開發者跳關】（A30）重新載入場景後從第三階段起點開始（任何狀態都可以，含對話、小遊戲、結算畫面）。
    /// 已經有第一次進入的快照就用它；沒有時用 fallbackSnapshot（null = 預設快照）。用時接續（開場、教學中跳從 0 開始）。
    /// </summary>
    public void DevReloadToPhase3(Phase3Snapshot fallbackSnapshot)
    {
        if (!DevMode)
        {
            return;
        }

        float carried = GetDevJumpCarriedElapsed();
        Debug.Log("[GameManager] 開發者跳到第三階段（重新載入場景，接續用時 " + carried.ToString("F1") + " 秒）。", this);
        Phase3Checkpoint.RequestDevStart(carried, fallbackSnapshot);
        ReloadActiveScene();
    }

    /// <summary>
    /// 【只給 A 的 PhaseManager 開發者跳關】（A30）重新載入場景後跳到故事一／二／三開始前、或寶箱前（任何狀態都可以）。
    /// 會清掉舊的第三階段快照（等於新的一局）；用時接續（開場、教學中跳從 0 開始）。
    /// </summary>
    public void DevReloadToJump(DevJumpTarget target)
    {
        if (!DevMode)
        {
            return;
        }

        if (Phase3Checkpoint.RequestDevJump(target, GetDevJumpCarriedElapsed()))
        {
            ReloadActiveScene();
        }
    }

    /// <summary>A30：開發者跳關要接續的用時。開場、新手教學中（還沒正式開始計時）→ 0；其他 → 目前用時（DECISIONS 3.0-D51）。</summary>
    private float GetDevJumpCarriedElapsed()
    {
        GamePhase phase = PhaseManager.Instance != null ? PhaseManager.Instance.CurrentPhase : GamePhase.Opening;
        GameState state = _state == GameState.Paused ? _stateBeforePause : _state;
        if (state == GameState.Opening || phase == GamePhase.Opening || phase == GamePhase.Tutorial)
        {
            return 0f;
        }
        return _elapsedTime;
    }

    /// <summary>
    /// 【只給 A 的 PhaseManager】（A30）開發者跳到故事前、寶箱前：場景重新載入後套用起點。
    /// 進入 Playing、用時 = 接續用時、HP = state.Hp、暴露值歸零、淨化 = purificationUnits（不觸發淨化飄字）、
    /// 背包 = state.Items（Inventory.SetCount）、開啟玩家操作、玩家移到指定位置（hasPose = false 時留在出生點）。
    /// 只在 Opening 狀態有效；回傳是否成功。不觸發 OnPhase3Retry、OnRoundStarted。
    /// </summary>
    public bool BeginFromDevJump(Phase3Snapshot state, float carriedElapsedTime, int purificationUnits,
                                 bool hasPose, Vector3 position, Quaternion rotation)
    {
        if (_state != GameState.Opening || state == null)
        {
            Debug.LogWarning("[GameManager] 只有 Opening 狀態才能套用開發者跳關起點（目前 " + _state + "）。", this);
            return false;
        }

        _state = GameState.Playing;
        _elapsedTime = Mathf.Max(0f, carriedElapsedTime);
        Time.timeScale = 1f;

        if (_playerHealth != null)
        {
            _playerHealth.ResetHp(state.Hp);
        }
        if (_exposureSystem != null)
        {
            _exposureSystem.ResetExposure();
        }

        // 呼叫時 PhaseManager 還在 Opening 階段，淨化改變只會觸發里程碑，不會自動進入第二階段
        SetPurificationUnits(purificationUnits);

        RestoreInventory(state);

        if (_playerController != null)
        {
            _playerController.SetControlEnabled(true);
            if (hasPose)
            {
                _playerController.TeleportTo(position, rotation);
            }
            else
            {
                Debug.LogWarning("[GameManager] 開發者跳關：找不到要放玩家的位置，玩家留在原本的出生點。", this);
            }
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Debug.Log("[GameManager] 開發者跳關起點：用時 " + _elapsedTime.ToString("F1") + " 秒、淨化 " + _purificationUnits
                  + "、" + state, this);
        return true;
    }

    /// <summary>
    /// 【只給 PhaseManager 使用（A19）】場景重新載入後，從第三階段起點開始：
    /// 進入 Playing、用時 = 接續的用時、HP 與道具還原成快照、暴露值歸零、開啟玩家操作並放到 Phase3StartPoint，
    /// 最後觸發 OnPhase3Retry。之後由 PhaseManager 進入第三階段（淨化 600 鎖住、BOSS 登場）。
    /// 只在 Opening 狀態有效；回傳是否成功。
    /// </summary>
    public bool BeginFromPhase3Checkpoint(Phase3Snapshot snapshot, float carriedElapsedTime)
    {
        if (_state != GameState.Opening || snapshot == null)
        {
            Debug.LogWarning("[GameManager] 只有 Opening 狀態、有快照時才能從第三階段起點開始（目前 " + _state + "）。", this);
            return false;
        }

        _state = GameState.Playing;
        _elapsedTime = Mathf.Max(0f, carriedElapsedTime);
        Time.timeScale = 1f;

        if (_playerHealth != null)
        {
            _playerHealth.ResetHp(snapshot.Hp);
        }
        if (_exposureSystem != null)
        {
            _exposureSystem.ResetExposure();
        }

        RestoreInventory(snapshot);
        PlacePlayerAtPhase3Start();

        Debug.Log("[GameManager] 從第三階段起點開始：用時 " + _elapsedTime.ToString("F1") + " 秒、快照 " + snapshot, this);
        OnPhase3Retry?.Invoke();
        return true;
    }

    /// <summary>A19：依快照設定 C 的背包（快照沒有記下道具、或場景沒有背包時不動）。</summary>
    private void RestoreInventory(Phase3Snapshot snapshot)
    {
        if (!snapshot.ItemsCaptured)
        {
            Debug.Log("[GameManager] 快照沒有記下道具，不還原背包。", this);
            return;
        }

        Inventory inventory = Inventory.Instance;
        if (inventory == null)
        {
            Debug.LogWarning("[GameManager] 場景裡沒有背包（Inventory），道具沒有還原。", this);
            return;
        }

        ItemType[] types = { ItemType.NicotinePatch, ItemType.NicotineGum, ItemType.NicotineSpray };
        foreach (ItemType type in types)
        {
            int count = 0;
            foreach (ItemStack stack in snapshot.Items)
            {
                if (stack.Type == type)
                {
                    count = stack.Count;
                }
            }
            inventory.SetCount(type, count);
        }
    }

    /// <summary>A19：開啟玩家操作（RouteManager 開場時關掉的），並放到 Phase3StartPoint（沒有就留在出生點）。</summary>
    private void PlacePlayerAtPhase3Start()
    {
        if (_playerController == null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return;
        }

        _playerController.SetControlEnabled(true);

        Phase3StartPoint startPoint = FindFirstObjectByType<Phase3StartPoint>();
        if (startPoint != null)
        {
            _playerController.TeleportTo(startPoint.transform.position, startPoint.transform.rotation);
        }
        else
        {
            Debug.LogWarning("[GameManager] 場景裡沒有 Phase3StartPoint，玩家留在原本的出生點。", this);
        }
    }

    /// <summary>【只給 PhaseManager 使用】結局動畫播完 → 勝利結算（血量分用打倒 BOSS 當下的 HP）。</summary>
    public void FinishWithVictory()
    {
        if (_state != GameState.Playing)
        {
            return;
        }
        if (!_bossDefeated)
        {
            Debug.LogWarning("[GameManager] BOSS 還沒被打倒，FinishWithVictory 已忽略。", this);
            return;
        }
        EndGame(true);
    }

    /// <summary>
    /// 【只給開發者工具用，B、C 不要使用】立即勝利或失敗（不經過正常流程）。開發者模式關閉時沒有作用。
    /// </summary>
    public void DevForceEnd(bool isWin)
    {
        if (!DevMode || _state != GameState.Playing)
        {
            return;
        }
        EndGame(isWin);
    }

    /// <summary>
    /// 【只給開發者工具用，B、C 不要使用】直接設定淨化進度（整數，0–1000）。
    /// 開發者模式關閉、或第三階段（淨化鎖住）時沒有作用。
    /// </summary>
    public void DevSetPurification(int units)
    {
        if (!DevMode || _state != GameState.Playing)
        {
            return;
        }
        if (_purificationLocked)
        {
            Debug.Log("[GameManager] 第三階段淨化進度固定 60%，已忽略 DevSetPurification(" + units + ")。", this);
            return;
        }
        int before = _purificationUnits;
        SetPurificationUnits(units);
        NotifyPurificationAdded(_purificationUnits - before, PurificationSource.Dev);
    }

    private void SetPurificationUnits(int units)
    {
        int newUnits = Mathf.Clamp(units, 0, PurificationMax);
        if (newUnits == _purificationUnits)
        {
            return;
        }

        _purificationUnits = newUnits;
        OnProgressChanged?.Invoke(PurificationProgress);
    }

    private IEnumerator DevAutoStartNextFrame()
    {
        yield return null;

        if (_state != GameState.Opening)
        {
            yield break;
        }

        PhaseManager phaseManager = PhaseManager.Instance;
        if (phaseManager == null)
        {
            Debug.LogWarning("[GameManager] devAutoStart：場景裡沒有 PhaseManager，只進入 Playing（沒有階段流程）。", this);
            BeginRun();
            yield break;
        }

        phaseManager.BeginTutorialPhase();
        if (_devAutoStart == DevAutoStartMode.Phase1)
        {
            phaseManager.NotifyTutorialFinished();
        }
    }

    private void HandleEscapeKey()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
        {
            return;
        }

        // Ended 狀態下 SetPaused 本身不會有作用
        SetPaused(_state != GameState.Paused);
    }

    private void HandlePlayerDied()
    {
        // HP 歸零 → 立即失敗（沒有倒地）。暫停中或還沒開始時不判定
        if (_state != GameState.Playing || _bossDefeated)
        {
            return;
        }

        // 新手教學期間不進結算：由 TutorialManager（A12）補滿 HP、從當下那一步繼續
        if (PhaseManager.Instance != null && PhaseManager.Instance.CurrentPhase == GamePhase.Tutorial)
        {
            Debug.Log("[GameManager] 新手教學中 HP 歸零，不進結算（補滿與重來由 TutorialManager 處理，A12）。", this);
            return;
        }

        EndGame(false);
    }

    private void EndGame(bool isWin)
    {
        if (_gameEnded)
        {
            return;
        }
        _gameEnded = true;
        _state = GameState.Ended;

        GamePhase endPhase = PhaseManager.Instance != null ? PhaseManager.Instance.CurrentPhase : GamePhase.Opening;

        // A18：失敗、而且在第三階段失敗，才可以從第三階段重新挑戰（GDD 10.6、11.3）
        _canRetryFromPhase3 = !isWin && endPhase == GamePhase.Phase3;

        // A18：計分用的用時與 HP 由這裡傳給 ScoreCalculator。
        // A19：_elapsedTime 是跨重新挑戰累計的用時（重新挑戰時從失敗那一刻接續）；
        // 打倒 BOSS 後這一局就結束，所以 _victoryHp 就是「最後一次打倒 BOSS 時的 HP」
        _lastResult = ScoreCalculator.Calculate(isWin, GetScoreHp(isWin), GetMaxHp(), _elapsedTime, GetSmokeSeconds(), _scoreSettings);
        _lastResult.CanRetryFromPhase3 = _canRetryFromPhase3;
        _lastResult.EndPhase = endPhase;

        if (_playerController != null)
        {
            // 這個方法會同時解鎖滑鼠
            _playerController.SetControlEnabled(false);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Debug.Log("[GameManager] 遊戲結束（A18 結算資料）：" + FormatResult(_lastResult), this);

        OnGameEnded?.Invoke(_lastResult);
    }

    /// <summary>
    /// 【只給開發者工具用，B、C 不要使用】假設「現在勝利」時的預估結算（用目前的用時與 HP；BOSS 已被打倒時用打倒那一刻的 HP）。
    /// 不會結束遊戲，也不會改變任何狀態。
    /// </summary>
    public ScoreResult DevPreviewVictoryScore()
    {
        return ScoreCalculator.Calculate(true, GetScoreHp(true), GetMaxHp(), _elapsedTime, GetSmokeSeconds(), _scoreSettings);
    }

    /// <summary>把結算資料整理成一行文字（Console、開發者工具用）。</summary>
    public static string FormatResult(ScoreResult r)
    {
        return (r.IsWin ? "勝利" : "失敗")
               + "｜結束階段 " + r.EndPhase
               + "｜用時 " + r.ClearTimeSeconds.ToString("F1") + " 秒"
               + "｜計分 HP " + r.RemainingHp.ToString("F1")
               + "｜血量分 " + r.HpScore.ToString("F2")
               + "｜用時分 " + r.TimeScore.ToString("F0")
               + "｜總分 " + r.TotalScore.ToString("F0") + (r.IsWin ? "" : "（畫面顯示「—」）")
               + "｜等第 " + r.Grade
               + "｜頭銜 " + r.Title
               + "｜可從第三階段重新挑戰 " + (r.CanRetryFromPhase3 ? "是" : "否")
               + "｜煙霧中秒數 " + r.SmokeSeconds.ToString("F1");
    }

    /// <summary>計分用的 HP：勝利而且 BOSS 已被打倒 → 打倒那一刻的 HP；其他 → 目前 HP。</summary>
    private float GetScoreHp(bool isWin)
    {
        float currentHp = _playerHealth != null ? _playerHealth.CurrentHp : 100f;
        return isWin && _bossDefeated ? _victoryHp : currentHp;
    }

    private float GetMaxHp()
    {
        return _playerHealth != null ? _playerHealth.MaxHp : 100f;
    }

    private float GetSmokeSeconds()
    {
        return _exposureSystem != null ? _exposureSystem.SmokeSeconds : 0f;
    }
}
