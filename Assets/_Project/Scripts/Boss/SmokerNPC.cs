using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 第三階段街上的吸菸者（爸爸、北友會兩位朋友、阿公，共 4 位）。實作 IQteInteractable、IInteractCondition，身上有 SmokeSource（半徑 4）。
/// 和第二階段故事裡的 NPC 是不同物件。
/// - 第一、二階段藏起來（看不到、碰不到、不冒煙）；進入第三階段時 PhaseManager 呼叫 Appear() 出現在 StreetPoint；
///   BOSS 戰正式開始時 PhaseManager 呼叫 BeginSmoking() 開始抽菸（冒煙、可以捏熄、算進 BOSS 回血）。
/// - 捏熄：面向 NPC（前方 90 度）、2 公尺內按 E 開始 QTE，10 秒內依序拼出 CLEAN、FRESH、CLEAR 或 HEALTH（開始的 E 不計入）。
///   QTE 期間不能移動、可以轉視角；被打不中斷；超時、離開範圍、BOSS 戰結束 → 失敗、進度歸零、可以馬上重試。
///   暫停中、「暫停計時」中 QTE 倒數停住。成功 → 永遠不再抽菸。
/// - E 鍵由 PlayerInteractor 讀，再交給 ActiveQte；C 的 QteBarUI 只負責顯示。
/// Prefab：SmokerNPC_○○.prefab（A，這支腳本＋SmokeSource＋碰撞體）裡巢狀 SmokerNPCVisual_○○.prefab（B，外觀）。
/// 規格見 docs/INTERFACES.md 第 15 節。
/// 【A16-2 完成】
/// 12/03：BOSS 戰開始後在站點半徑 4 公尺內隨意走動（玩家靠近、QTE 中停下）。
/// </summary>
public class SmokerNPC : MonoBehaviour, IQteInteractable, IInteractCondition
{
    private static readonly List<SmokerNPC> _all = new List<SmokerNPC>();
    private static SmokerNPC _activeQte;

    [Header("顯示")]
    [Tooltip("名字，例如「阿公」")]
    [SerializeField] private string _displayName = "吸菸者";

    [Tooltip("HUD 互動提示")]
    [SerializeField] private string _prompt = "按「E」熄菸";

    [Tooltip("計算互動距離的位置。留空用 NPC 本身")]
    [SerializeField] private Transform _interactPoint;

    [Header("位置（B 在 GameScene 拖進來）")]
    [Tooltip("第三階段站在街上的位置（出現、開始抽菸時會被放到這裡）。留空 = NPC 原本的位置")]
    [SerializeField] private Transform _streetPoint;

    [Tooltip("勾選 = 第一、二階段藏起來，進入第三階段才出現（正式遊戲要勾）")]
    [SerializeField] private bool _hiddenUntilPhase3 = true;

    [Header("捏熄判定")]
    [Tooltip("玩家要在幾公尺內（水平距離）")]
    [SerializeField] private float _snuffDistance = 2f;

    [Tooltip("玩家正前方幾度內（90 = 左右各 45 度）")]
    [SerializeField] private float _snuffAngle = 90f;

    [Header("QTE 連打")]
    [Tooltip("要連打 E 幾下（第一下就算）")]
    [SerializeField] private int _qteRequiredPresses = 8;

    [Tooltip("幾秒內要完成")]
    [SerializeField] private float _qteDuration = 3.5f;

    [Header("BOSS 戰隨意走動（12/03）")]
    [Tooltip("勾選 = BOSS 戰開始後在站點附近隨意走動")]
    [SerializeField] private bool _wanderInBossFight = true;
    [Tooltip("只在站點（StreetPoint）半徑幾公尺內走動，不會離開")]
    [SerializeField] private float _wanderRadius = 4f;
    [Tooltip("走路速度（公尺／秒）")]
    [SerializeField] private float _wanderSpeed = 1.1f;
    [Tooltip("走到目的地後停幾秒（隨機範圍）")]
    [SerializeField] private Vector2 _wanderPauseRange = new Vector2(1f, 3f);
    [Tooltip("玩家在幾公尺內時停下來（方便捏熄）")]
    [SerializeField] private float _wanderStopNearPlayer = 3f;

    private SmokeSource _smokeSource;
    private bool _wandering;
    private Vector3 _wanderCenter;
    private Vector3 _wanderTarget;
    private bool _hasWanderTarget;
    private float _wanderPause;
    private float _wanderStuckTimer;
    private float _footOffset = -1f;
    private Collider[] _colliders;
    private readonly List<GameObject> _hiddenChildren = new List<GameObject>();
    private Vector3 _homePosition;
    private Quaternion _homeRotation;
    private Transform _player;

    private bool _isVisible = true;
    private bool _isSmoking;
    private bool _isSnuffed;
    private int _qtePresses;
    private float _qteTimeRemaining;

    // 四個健康單字；相鄰兩次不抽到同一個，所有單字固定 10 秒（2026-12-20 難度調整，原本 12）。
    private static readonly string[] QteWords = { "CLEAN", "FRESH", "CLEAR", "HEALTH" };
    private static int _lastWordIndex = -1;
    private const int ComboLength = 6;
    private readonly List<Key> _qteComboKeys = new List<Key>(ComboLength);
    private readonly List<string> _qteComboLabels = new List<string>(ComboLength);
    private int _qteLastInputFrame = -1;
    private int _qteStartFrame = -1;
    private float _qteMissFlashUntil = -1f;

    /// <summary>所有吸菸 NPC（C 的小地圖用；藏起來的也在裡面，請看 IsVisible）。</summary>
    public static IReadOnlyList<SmokerNPC> All => _all;

    /// <summary>還在抽菸的人數（BOSS 回血用）。</summary>
    public static int SmokingCount
    {
        get
        {
            int count = 0;
            foreach (SmokerNPC npc in _all)
            {
                if (npc != null && npc.IsSmoking)
                {
                    count++;
                }
            }
            return count;
        }
    }

    /// <summary>正在 QTE 的那位；沒有時為 null。C 的 QteBarUI 每幀讀它的 QteTimeRemaining。</summary>
    public static SmokerNPC ActiveQte => _activeQte;

    /// <summary>還在抽菸的人數改變時觸發（開始抽菸、被捏熄）。參數：目前人數。</summary>
    public static event Action<int> OnSmokingCountChanged;

    /// <summary>任何一位被捏熄時觸發（B 熄菸特效、C 小地圖、A 的 BossController 判斷最終局面）。static 事件：OnDisable 一定要取消監聽。</summary>
    public static event Action<SmokerNPC> OnAnySnuffed;

    /// <summary>QTE 開始時觸發。C 的 QteBarUI 顯示。</summary>
    public static event Action<SmokerNPC> OnQteStarted;

    /// <summary>QTE 字母進度或按錯提示更新時觸發。參數：NPC、已按幾下、總共要幾下。C 的 QteBarUI 更新進度。</summary>
    public static event Action<SmokerNPC, int, int> OnQteProgress;

    /// <summary>QTE 結束時觸發。參數：NPC、是否成功。C 的 QteBarUI 隱藏。</summary>
    public static event Action<SmokerNPC, bool> OnQteEnded;

    /// <summary>這位被捏熄時觸發（B 熄菸特效）。</summary>
    public event Action<SmokerNPC> OnSnuffed;

    /// <summary>這位開始抽菸時觸發（B 點菸、拿菸動畫）。</summary>
    public event Action<SmokerNPC> OnBeganSmoking;

    /// <summary>是否還在抽菸（小地圖圖示：false = 熄滅或還沒開始）。</summary>
    public bool IsSmoking => _isSmoking;

    /// <summary>是否已經被捏熄（永遠不能再抽）。</summary>
    public bool IsSnuffed => _isSnuffed;

    /// <summary>是否看得到（第一、二階段藏起來時 false）。C 的小地圖只顯示 true 的。</summary>
    public bool IsVisible => _isVisible;

    /// <summary>名字，例如「阿公」。</summary>
    public string DisplayName => _displayName;

    /// <summary>第三階段站的位置。B16 的登場演出可以把 NPC 從吸菸室移動到這裡；BOSS 戰開始時 A 會再放到這裡一次。</summary>
    public Transform StreetPoint => _streetPoint;

    /// <summary>（A29）捏熄判定距離（水平，公尺）。BossHintDirector 用來判斷「靠近吸菸 NPC」。</summary>
    public float SnuffDistance => _snuffDistance;

    /// <summary>QTE 已按對幾鍵。</summary>
    public int QtePresses => _qtePresses;

    /// <summary>QTE 單字的字母數（5 或 6）。</summary>
    public int QteRequired => _qteComboKeys.Count > 0 ? _qteComboKeys.Count : ComboLength;

    /// <summary>QTE 還剩幾秒。</summary>
    public float QteTimeRemaining => _qteTimeRemaining;

    /// <summary>QTE 總秒數。</summary>
    public float QteDuration => 10f;

    /// <summary>目前單字的各字母（例如 C、L、E、A、N）。</summary>
    public IReadOnlyList<string> QteComboLabels => _qteComboLabels;

    /// <summary>剛剛是否按錯鍵（給 UI 閃紅提示用）。</summary>
    public bool QteJustMissed => Time.unscaledTime < _qteMissFlashUntil;

    /// <summary>HUD 顯示的提示。</summary>
    public string InteractPrompt => "按「E」熄菸";

    /// <summary>正在抽菸、看得到、BOSS 戰進行中（地面或天上）時才能互動。距離與面向另外由 CanInteractFrom 判斷。</summary>
    public bool CanInteract => _isSmoking && _isVisible && IsBossFightActive();

    /// <summary>計算互動距離的位置。</summary>
    public Transform InteractPoint => _interactPoint != null ? _interactPoint : transform;

    /// <summary>QTE 是否正在進行中（ActiveQte 是自己）。</summary>
    public bool IsQteActive => _activeQte == this;

    /// <summary>每次進入 Play 時清掉 static 的狀態。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _all.Clear();
        _activeQte = null;
        _lastWordIndex = -1;
        OnSmokingCountChanged = null;
        OnAnySnuffed = null;
        OnQteStarted = null;
        OnQteProgress = null;
        OnQteEnded = null;
    }

    private void Awake()
    {
        _smokeSource = GetComponent<SmokeSource>();
        if (_smokeSource == null)
        {
            Debug.LogWarning("[SmokerNPC] " + _displayName + " 身上沒有 SmokeSource，抽菸時不會冒煙。請用選單 Tools/Smokee/A - A16 建立吸菸 NPC Prefab。", this);
        }
        else
        {
            _smokeSource.IsEmitting = false;
            _smokeSource.AffectedByRefusal = false;
        }

        _colliders = GetComponents<Collider>();
        _homePosition = transform.position;
        _homeRotation = transform.rotation;

        if (_hiddenUntilPhase3)
        {
            SetVisible(false);
        }
    }

    private void OnEnable()
    {
        if (!_all.Contains(this))
        {
            _all.Add(this);
        }
    }

    private void OnDisable()
    {
        if (_activeQte == this)
        {
            EndQte(false, "NPC 被停用");
        }
        _all.Remove(this);
    }

    private void Update()
    {
        UpdateWander(Time.deltaTime);

        if (_activeQte != this)
        {
            return;
        }

        if (!IsBossFightActive())
        {
            EndQte(false, "BOSS 戰已經不在進行");
            return;
        }

        // 暫停選單、對話等「暫停計時」期間倒數停住
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && (gameManager.State != GameState.Playing || gameManager.IsTimerPaused))
        {
            return;
        }

        _qteTimeRemaining -= Time.deltaTime;
        if (_qteTimeRemaining <= 0f)
        {
            _qteTimeRemaining = 0f;
            EndQte(false, "超過時間");
            return;
        }

        Transform player = GetPlayer();
        if (player != null && !CanInteractFrom(player))
        {
            EndQte(false, "離開範圍或沒有面向 NPC");
            return;
        }

        UpdateComboInput();
    }

    private void UpdateComboInput()
    {
        if (Time.frameCount == _qteStartFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null || _qteComboKeys.Count == 0 || _qtePresses >= _qteComboKeys.Count) return;

        // E 一律由 PlayerInteractor 的 RegisterQtePress 轉交，避免重複讀取。
        foreach (var control in kb.allKeys)
        {
            if (control.keyCode == Key.E || !control.wasPressedThisFrame) continue;
            string label = control.keyCode.ToString();
            if (label.Length == 1 && label[0] >= 'A' && label[0] <= 'Z')
            {
                RegisterComboKey(control.keyCode);
                return;
            }
        }
    }

    private void RegisterComboKey(Key key)
    {
        if (_activeQte != this || Time.frameCount == _qteStartFrame || Time.frameCount == _qteLastInputFrame) return;
        if (_qtePresses >= _qteComboKeys.Count || _qteTimeRemaining <= 0f) return;
        var manager = GameManager.Instance;
        if (manager && (manager.State != GameState.Playing || manager.IsTimerPaused)) return;
        _qteLastInputFrame = Time.frameCount;
        if (key == _qteComboKeys[_qtePresses]) CountPress();
        else
        {
            // 按錯只提示，已拼出的字母與剩餘時間保持不變。
            _qteMissFlashUntil = Time.unscaledTime + 0.35f;
            OnQteProgress?.Invoke(this, _qtePresses, QteRequired);
        }
    }

    /// <summary>玩家要面向它（角色前方 _snuffAngle 度內）、_snuffDistance 公尺內（水平距離）。</summary>
    public bool CanInteractFrom(Transform player)
    {
        Vector3 toNpc = InteractPoint.position - player.position;
        toNpc.y = 0f;
        if (toNpc.magnitude > _snuffDistance)
        {
            return false;
        }

        Vector3 forward = player.forward;
        forward.y = 0f;
        if (toNpc.sqrMagnitude < 0.0001f || forward.sqrMagnitude < 0.0001f)
        {
            return true;
        }

        return Vector3.Angle(forward, toNpc) <= _snuffAngle * 0.5f;
    }

    /// <summary>玩家按 E 時呼叫（只有 PlayerInteractor 會呼叫）→ 開始隨機單字拼寫 QTE。</summary>
    public void Interact()
    {
        if (!CanInteract || _activeQte != null)
        {
            return;
        }

        BeginWordQte();
    }

    private void BeginWordQte()
    {
        _activeQte = this;
        _qtePresses = 0;
        _qteStartFrame = Time.frameCount;
        _qteLastInputFrame = -1;
        _qteMissFlashUntil = -1f;
        _qteTimeRemaining = QteDuration;
        GenerateRandomCombo();
        Debug.Log("[SmokerNPC] " + _displayName + "：單字 QTE 開始！" + string.Join(" → ", _qteComboLabels), this);
        OnQteStarted?.Invoke(this);
    }

    private void GenerateRandomCombo()
    {
        _qteComboKeys.Clear();
        _qteComboLabels.Clear();
        int index = _lastWordIndex < 0
            ? UnityEngine.Random.Range(0, QteWords.Length)
            : (UnityEngine.Random.Range(1, QteWords.Length) + _lastWordIndex) % QteWords.Length;
        _lastWordIndex = index;
        foreach (char letter in QteWords[index])
        {
            _qteComboKeys.Add((Key)System.Enum.Parse(typeof(Key), letter.ToString()));
            _qteComboLabels.Add(letter.ToString());
        }
    }

    /// <summary>只由 PlayerInteractor 轉交 E；開始 QTE 的那一幀不計入拼字。</summary>
    public void RegisterQtePress()
    {
        RegisterComboKey(Key.E);
    }

    /// <summary>【只給 PhaseManager】進入第三階段：出現在 StreetPoint（還不抽菸、不冒煙）。B16 的登場演出之後可以再移動它。</summary>
    public void Appear()
    {
        if (_isVisible)
        {
            return; // 已經出現了（或沒有勾「第三階段才出現」）
        }
        MoveToStreetPoint();
        SetVisible(true);
    }

    /// <summary>【只給 PhaseManager】BOSS 戰開始時開始抽菸：放回 StreetPoint、冒煙（半徑 4）、可以捏熄。已經被捏熄的不會再抽。</summary>
    public void BeginSmoking()
    {
        if (_isSnuffed || _isSmoking)
        {
            return;
        }

        MoveToStreetPoint();
        SetVisible(true);
        StartWandering();
        _isSmoking = true;
        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = true;
        }
        Debug.Log("[SmokerNPC] " + _displayName + " 開始抽菸。", this);
        OnBeganSmoking?.Invoke(this);
        OnSmokingCountChanged?.Invoke(SmokingCount);
    }

    /// <summary>【只給 A 的 DevTools】直接捏熄（QTE 進行中就當作成功）。需要 devMode。</summary>
    public void DevSnuff()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && !gameManager.DevMode)
        {
            return;
        }
        if (_activeQte == this)
        {
            EndQte(true, "開發者按鍵");
            return;
        }
        if (_isSmoking)
        {
            Snuff();
        }
    }

    private void CountPress()
    {
        _qtePresses++;
        int required = QteRequired;
        Debug.Log("[SmokerNPC] " + _displayName + "：按對第 " + _qtePresses + " / " + required + " 鍵（剩 " + _qteTimeRemaining.ToString("F2") + " 秒）", this);
        OnQteProgress?.Invoke(this, _qtePresses, required);

        if (_qtePresses >= required)
        {
            EndQte(true, "單字完成");
        }
    }

    /// <summary>結束 QTE。成功 → 捏熄；失敗 → 進度歸零，可以馬上重試。</summary>
    private void EndQte(bool success, string reason)
    {
        if (_activeQte != this)
        {
            return;
        }

        _activeQte = null;
        if (!success)
        {
            _qtePresses = 0;
            _qteTimeRemaining = 0f;
        }
        Debug.Log("[SmokerNPC] " + _displayName + "：QTE " + (success ? "成功" : "失敗") + "（" + reason + "）", this);
        OnQteEnded?.Invoke(this, success);

        if (success)
        {
            Snuff();
        }
    }

    /// <summary>菸被捏熄：停止冒煙、永遠不再抽，觸發事件（最後一位 → BossController 進入最終局面）。</summary>
    private void Snuff()
    {
        if (_isSnuffed)
        {
            return;
        }

        _isSmoking = false;
        _isSnuffed = true;
        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = false;
        }
        HeldCigarette.DropAllUnder(transform); // D01：手上的香菸掉到地上變菸蒂

        int remaining = SmokingCount;
        Debug.Log("[SmokerNPC] " + _displayName + " 的菸被捏熄了！還在抽菸：" + remaining + " 位", this);
        OnSnuffed?.Invoke(this);
        OnAnySnuffed?.Invoke(this);
        OnSmokingCountChanged?.Invoke(remaining);
    }

    /// <summary>BOSS 戰開始：以目前位置（站點）為中心開始隨意走動。</summary>
    private void StartWandering()
    {
        if (!_wanderInBossFight || _wandering)
        {
            return;
        }
        _wandering = true;
        // 模型腳底原點即為 y=0，開始走動前先精準貼齊地面避免腳陷入土中
        _footOffset = 0f;
        transform.position = SnapToGroundSurface(transform.position);
        _wanderCenter = transform.position;
        _hasWanderTarget = false;
        _wanderPause = UnityEngine.Random.Range(_wanderPauseRange.x, _wanderPauseRange.y);
    }

    /// <summary>
    /// 隨意走動：BOSS 戰進行中（地面、天上、最終局面）、看得到、不在 QTE、玩家不在旁邊時才走；
    /// 目的地一律在站點半徑 _wanderRadius 內，所以不會離開這塊地。被擋住就換目的地。
    /// </summary>
    private void UpdateWander(float deltaTime)
    {
        if (!_wandering || !_isVisible || _activeQte == this)
        {
            return;
        }
        BossController boss = BossController.Instance;
        if (boss == null || !(boss.State == BossState.Ground || boss.State == BossState.Sky || boss.State == BossState.Final))
        {
            return;
        }
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && (gameManager.State != GameState.Playing || gameManager.IsTimerPaused))
        {
            return;
        }

        Transform player = GetPlayer();
        if (player != null)
        {
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.magnitude <= _wanderStopNearPlayer)
            {
                // 玩家靠近：停下來、轉向玩家
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), deltaTime * 4f);
                }
                return;
            }
        }

        if (!_hasWanderTarget)
        {
            _wanderPause -= deltaTime;
            if (_wanderPause > 0f)
            {
                return;
            }
            Vector2 offset = UnityEngine.Random.insideUnitCircle * _wanderRadius;
            _wanderTarget = _wanderCenter + new Vector3(offset.x, 0f, offset.y);
            _hasWanderTarget = true;
            _wanderStuckTimer = 0f;
        }

        Vector3 to = _wanderTarget - transform.position;
        to.y = 0f;
        if (to.magnitude <= 0.2f)
        {
            FinishWanderLeg();
            return;
        }

        Vector3 dir = to.normalized;
        float step = Mathf.Min(_wanderSpeed * deltaTime, to.magnitude);

        // 前面有東西擋住（牆、車、其他 NPC、玩家）→ 換目的地
        Vector3 origin = transform.position + Vector3.up * (1f - _footOffset);
        foreach (RaycastHit hit in Physics.SphereCastAll(origin, 0.35f, dir, 0.6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
            {
                continue;
            }
            _wanderStuckTimer += deltaTime;
            if (_wanderStuckTimer > 0.3f)
            {
                FinishWanderLeg();
            }
            return;
        }

        Vector3 next = transform.position + dir * step;
        // 貼著真實地面走（避免踩進土裡或爬上灌木／路邊物件）
        Vector3 snapped = SnapToGroundSurface(next);
        if (Mathf.Abs(snapped.y - transform.position.y) <= 0.65f)
        {
            next.y = snapped.y;
        }
        transform.position = next;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), deltaTime * 6f);
    }

    private void FinishWanderLeg()
    {
        _hasWanderTarget = false;
        _wanderPause = UnityEngine.Random.Range(_wanderPauseRange.x, _wanderPauseRange.y);
    }

    private void MoveToStreetPoint()
    {
        if (_streetPoint != null)
        {
            transform.SetPositionAndRotation(SnapToGroundSurface(_streetPoint.position), _streetPoint.rotation);
        }
        else
        {
            transform.SetPositionAndRotation(SnapToGroundSurface(_homePosition), _homeRotation);
        }
    }

    /// <summary>將吸菸者精準貼齊草地／人行道／馬路表面，避免 StreetPoint 過低導致雙腳陷進土裡。</summary>
    public Vector3 SnapToGroundSurface(Vector3 pos)
    {
        float rayTopY = Mathf.Max(pos.y, 0f) + 3.2f;
        float maxGroundY = Mathf.Max(pos.y + 0.85f, 1.4f);
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(pos.x, rayTopY, pos.z), Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore);
        bool found = false;
        float bestY = pos.y;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (h.normal.y < 0.75f) continue;
            if (h.point.y > maxGroundY) continue;
            Transform ht = h.transform;
            if (ht == transform || ht.IsChildOf(transform)) continue;
            if (ht.GetComponentInParent<SmokerNPC>() != null) continue;
            if (ht.GetComponentInParent<PlayerController>() != null) continue;
            if (ht.GetComponentInParent<BossController>() != null) continue;

            string n = ht.name;
            if (n.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Leaf", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Leaves", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Roof", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Fence", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Hedge", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Bush", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Car", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Sign", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Bench", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Trash", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("Building", StringComparison.OrdinalIgnoreCase) >= 0
                || n.IndexOf("House", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            if (!found || h.point.y > bestY)
            {
                found = true;
                bestY = h.point.y;
            }
        }
        return found ? new Vector3(pos.x, bestY + 0.02f, pos.z) : pos;
    }

    /// <summary>藏起來／出現：開關根物件的碰撞體與所有子物件（B 的外觀）。藏起來時不冒煙。</summary>
    private void SetVisible(bool visible)
    {
        if (_isVisible == visible)
        {
            return;
        }
        _isVisible = visible;

        if (_colliders != null)
        {
            foreach (Collider bodyCollider in _colliders)
            {
                if (bodyCollider != null)
                {
                    bodyCollider.enabled = visible;
                }
            }
        }

        if (!visible)
        {
            // 記下原本開著的子物件，出現時只打開這些
            _hiddenChildren.Clear();
            foreach (Transform child in transform)
            {
                if (child.gameObject.activeSelf)
                {
                    _hiddenChildren.Add(child.gameObject);
                    child.gameObject.SetActive(false);
                }
            }
            if (_smokeSource != null)
            {
                _smokeSource.IsEmitting = false;
            }
        }
        else
        {
            foreach (GameObject child in _hiddenChildren)
            {
                if (child != null)
                {
                    child.SetActive(true);
                }
            }
            _hiddenChildren.Clear();
        }
    }

    private Transform GetPlayer()
    {
        if (_player == null)
        {
            PlayerController controller = FindFirstObjectByType<PlayerController>();
            if (controller != null)
            {
                _player = controller.transform;
            }
        }
        return _player;
    }

    /// <summary>BOSS 在地面或天上（BOSS 戰進行中、還沒到最終局面或被打倒）。</summary>
    private static bool IsBossFightActive()
    {
        BossController boss = BossController.Instance;
        return boss != null && (boss.State == BossState.Ground || boss.State == BossState.Sky);
    }

    private void OnValidate()
    {
        _snuffDistance = Mathf.Max(0.1f, _snuffDistance);
        _snuffAngle = Mathf.Clamp(_snuffAngle, 1f, 360f);
        _qteRequiredPresses = Mathf.Max(1, _qteRequiredPresses);
        _qteDuration = Mathf.Max(0.1f, _qteDuration);
        _wanderRadius = Mathf.Max(0f, _wanderRadius);
        _wanderSpeed = Mathf.Max(0f, _wanderSpeed);
        _wanderPauseRange.x = Mathf.Max(0f, _wanderPauseRange.x);
        _wanderPauseRange.y = Mathf.Max(_wanderPauseRange.x, _wanderPauseRange.y);
    }
}
