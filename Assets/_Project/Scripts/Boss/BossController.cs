using System;
using UnityEngine;

/// <summary>
/// BOSS 大煙怪的狀態機：登場 → 天上 12 秒 ⇄ 地面 8 秒 → 菸全部捏熄後永久在地面（Final）→ 被打倒。
/// 掛在 BOSS 根物件，同一個物件還有 BossHealth、BossAttack、SmokeSource（半徑 7）。
/// 這支腳本控制根物件的實際高度（起飛、降落、天上高度等級）；外觀縮放由 B 依 SizeScale／OnSizeLevelChanged 處理，
/// A 只把根物件的碰撞體（噴霧、近戰打得到的範圍）和菸圈發射點跟著 SizeScale 縮放。
/// BOSS 戰開始前（Inactive、Intro）不攻擊、不受傷、不冒煙；遊戲暫停、「暫停計時」中所有計時、移動與攻擊都停。
/// 規格見 docs/INTERFACES.md 第 14 節。
/// 【A14 完成】Inactive → Intro → Ground → Defeated。
/// 【A16-1 完成】開打先在天上、天上 12 秒 ⇄ 地面 8 秒輪流（起飛、降落各 1.5 秒）、高度等級（血量每 25% 一級，回血會升回去）。
/// 【A16-2 完成】最後一位吸菸 NPC 被捏熄 → Final（立刻降落、永久在地面）。【A19】重新挑戰重設。
/// 【A28 完成】天上會在移動範圍內（PlayAreaWalls 圍出的範圍、離玩家 25 公尺內）到處飛，撞到建築就換方向（不穿過）；
/// 平常面向飛行方向，發射菸圈前才轉向玩家。被玩家打中會真的後退（ApplyKnockback）。
/// 降落（天上時間到、捏熄所有菸蒂進入 Final）時**先照原路飛回原點（開戰位置）再降落**；地面、Final 落地後不走動。
/// 「地面位置」_groundPosition 現在代表 BOSS 目前的水平位置（高度固定在開戰時的地面高度，假設地面是平的）。
/// </summary>
public class BossController : MonoBehaviour
{
    /// <summary>場景中唯一的 BOSS。</summary>
    public static BossController Instance { get; private set; }

    [Header("登場前隱藏")]
    [Tooltip("勾選：還沒登場（Inactive）時看不到、碰不到，進入第三階段開始登場時才出現")]
    [SerializeField] private bool _hiddenUntilIntro = true;

    [Header("狀態時間（秒）")]
    [Tooltip("地面停留時間（包含降落的時間）")]
    [SerializeField] private float _groundDuration = 8f;

    [Tooltip("天上停留時間（包含起飛的時間）")]
    [SerializeField] private float _skyDuration = 12f;

    [Tooltip("起飛、降落、天上換高度各花幾秒【暫定】")]
    [SerializeField] private float _flyDuration = 1.5f;

    [Header("天上高度與體型（血量每降 25% 一級，第 0 級是滿血）")]
    [Tooltip("各級的飛行高度（公尺，從地面位置往上算）【暫定】")]
    [SerializeField] private float[] _skyHeights = { 12f, 10f, 8f, 6f };

    [Tooltip("各級的體型倍率【暫定】。B 用它縮放外觀；A 用它縮放碰撞體與菸圈發射點")]
    [SerializeField] private float[] _sizeScales = { 1f, 0.85f, 0.7f, 0.55f };

    [Header("位置（B 在 GameScene 拖進來）")]
    [Tooltip("BOSS 在地面時的位置（天上時在它的正上方）。留空 = BOSS 原本的位置")]
    [SerializeField] private Transform _groundPoint;

    [Header("任務提示文字")]
    [Tooltip("BOSS 戰開始時的任務提示")]
    [SerializeField] private string _fightHint = "捏熄吸菸者的菸，打倒大煙怪！";
    [Tooltip("菸全部捏熄後的任務提示")]
    [SerializeField] private string _finalHint = "打倒大煙怪！";

    [Header("轉向")]
    [Tooltip("BOSS 戰中（地面、天上）每秒最多轉幾度面向玩家（只轉水平方向）")]
    [SerializeField] private float _turnSpeed = 360f;

    [Header("（A28）移動範圍")]
    [Tooltip("移動範圍：四面牆的父物件（裡面的碰撞體圍出範圍）。留空 = 自動找場景裡名叫 PlayAreaWalls 的物件")]
    [SerializeField] private Transform _moveAreaRoot;

    [Tooltip("從牆往內縮幾公尺（含牆的厚度）")]
    [SerializeField] private float _moveAreaMargin = 5f;

    [Tooltip("找不到牆時，以 BOSS 開戰位置為中心、半徑幾公尺內移動（例如 TestScene_A）")]
    [SerializeField] private float _fallbackAreaRadius = 12f;

    [Header("（A28）天上飛行")]
    [Tooltip("天上的水平飛行速度（公尺／秒）【暫定】")]
    [SerializeField] private float _skyMoveSpeed = 4f;

    [Tooltip("挑下一個目標點時，離玩家最多幾公尺（也一定在移動範圍內）")]
    [SerializeField] private float _skyTargetRadiusAroundPlayer = 25f;

    [Tooltip("下一個目標點至少離目前位置幾公尺（太近看不出在飛）")]
    [SerializeField] private float _skyTargetMinDistance = 5f;

    [Tooltip("飛向同一個目標點最多幾秒，超過就換一個（避免卡住）")]
    [SerializeField] private float _skyRetargetSeconds = 8f;

    [Tooltip("發射菸圈前幾秒開始轉向玩家（其他時間面向飛行方向）")]
    [SerializeField] private float _faceBeforeFireSeconds = 0.8f;

    [Tooltip("降落前飛回原點的水平速度（公尺／秒）【暫定】")]
    [SerializeField] private float _returnSpeed = 8f;

    [Header("（A28）障礙物")]
    [Tooltip("哪些 Layer 會擋住 BOSS（建築物、牆）。Trigger、玩家、菸怪、NPC（有 CharacterController 的）不會擋")]
    [SerializeField] private LayerMask _obstacleMask = ~0;

    [Tooltip("離地多高以下的東西不算障礙物（公尺），避免被人行道、路緣擋住")]
    [SerializeField] private float _obstacleIgnoreBelow = 1f;

    private const string BossHintSource = "Boss";
    private const int LevelCount = 4;

    private BossState _state = BossState.Inactive;
    private BossHealth _health;
    private BossAttack _attack;
    private SmokeSource _smokeSource;
    private CapsuleCollider _collider;
    private Transform _ringMuzzle;
    private Transform _player;
    private int _sizeLevel = 0;
    private float _stateTimeRemaining = 0f;

    // 高度：從地面位置往上算。_targetHeight 由狀態與等級決定，_currentHeight 用 _verticalSpeed 移過去
    private Vector3 _groundPosition;
    private float _currentHeight = 0f;
    private float _targetHeight = 0f;
    private float _verticalSpeed = 0f;

    // A28：移動範圍（長方形 = 牆；圓形 = 找不到牆時）、天上的目標點、面向
    private bool _hasMoveArea;
    private bool _moveAreaIsCircle;
    private Vector2 _moveAreaMin;
    private Vector2 _moveAreaMax;
    private Vector3 _moveAreaCenter;
    private string _moveAreaSource = "（還沒開戰）";
    private bool _hasSkyTarget;
    private Vector3 _skyTarget;
    private float _skyTargetTimer;
    private Vector3 _moveDirection;
    private bool _lastMoveBlocked;

    // A28：飛回原點。原點 = 開戰位置；_breadcrumbs = 從原點出發後每段直線的起點（第 0 個是原點），回程照原路走
    private Vector3 _homePosition;
    private readonly System.Collections.Generic.List<Vector3> _breadcrumbs = new System.Collections.Generic.List<Vector3>();
    private const int MaxBreadcrumbs = 64;
    private bool _isReturningHome;
    private int _returnWaypoint = -1;
    private bool _returnForceThrough;
    private const float ObstacleSkin = 0.1f;
    private readonly RaycastHit[] _obstacleHits = new RaycastHit[16];

    // 碰撞體、發射點的原始大小（體型縮放用）
    private float _baseColliderRadius;
    private float _baseColliderHeight;
    private Vector3 _baseColliderCenter;
    private Vector3 _baseMuzzleLocalPosition;

    // 登場前隱藏：記住被關掉的外觀與碰撞體，出現時只打開這些（原本就關著的不會被打開）
    private readonly System.Collections.Generic.List<Renderer> _hiddenRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Collider> _hiddenColliders = new System.Collections.Generic.List<Collider>();
    private bool _isHidden = false;

    /// <summary>目前 BOSS 狀態。</summary>
    public BossState State => _state;

    /// <summary>體型等級 0–3（血量每降 25% 加一級：飛得更低、體型更小；回血超過門檻會升回去）。</summary>
    public int SizeLevel => _sizeLevel;

    /// <summary>目前等級的體型倍率（1、0.85、0.7、0.55【暫定】）。B 用它縮放 BossVisual。</summary>
    public float SizeScale => GetLevelValue(_sizeScales, _sizeLevel, 1f);

    /// <summary>目前狀態還剩幾秒切換（地面、天上才有；其他狀態是 0）。B 可以做預告特效。</summary>
    public float StateTimeRemaining => _stateTimeRemaining;

    /// <summary>目前離地面位置的高度（公尺）。</summary>
    public float CurrentHeight => _currentHeight;

    /// <summary>正在前往的高度（公尺）。地面 0；天上 = 目前等級的飛行高度。</summary>
    public float TargetHeight => _targetHeight;

    /// <summary>是否正在起飛、降落或換高度。</summary>
    public bool IsMovingVertically => !Mathf.Approximately(_currentHeight, _targetHeight);

    /// <summary>（A28）是否正在飛回原點（準備降落）。這段期間不揮拳；天上狀態時菸圈照常。</summary>
    public bool IsReturningHome => _isReturningHome;

    /// <summary>【開發者工具用】（A28）移動範圍的來源、天上的目標點、上一步有沒有撞到。</summary>
    public string DevMovementText =>
        "範圍：" + _moveAreaSource
        + (_isReturningHome
            ? "　【回原點中】經過點 " + _breadcrumbs.Count + (_returnForceThrough ? "（回不去，直接穿過）" : "")
            : "　目標點：" + (_hasSkyTarget ? _skyTarget.ToString("F0") : "（無）"))
        + (_lastMoveBlocked ? "　【剛撞到，換方向】" : "");

    /// <summary>BOSS 狀態改變時觸發。參數：新狀態。B 播起飛、降落、最終局面、倒下的動畫。</summary>
    public event Action<BossState> OnStateChanged;

    /// <summary>體型等級改變時觸發。參數：新等級 0–3。B 換縮小特效（縮放倍率讀 SizeScale）。</summary>
    public event Action<int> OnSizeLevelChanged;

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
            Debug.LogWarning("[BossController] 場景中有超過一個 BOSS，請只保留一個。", this);
            return;
        }
        Instance = this;

        _health = GetComponent<BossHealth>();
        _attack = GetComponent<BossAttack>();
        _smokeSource = GetComponent<SmokeSource>();
        if (_health == null || _attack == null || _smokeSource == null)
        {
            Debug.LogWarning("[BossController] BOSS 根物件上缺少 BossHealth／BossAttack／SmokeSource，請用選單 Tools/Smokee/A - A14 建立 BOSS Prefab。", this);
        }

        _collider = GetComponent<CapsuleCollider>();
        if (_collider != null)
        {
            _baseColliderRadius = _collider.radius;
            _baseColliderHeight = _collider.height;
            _baseColliderCenter = _collider.center;
        }
        _ringMuzzle = transform.Find("RingMuzzle");
        if (_ringMuzzle != null)
        {
            _baseMuzzleLocalPosition = _ringMuzzle.localPosition;
        }

        _groundPosition = transform.position;

        // BOSS 戰開始前不冒煙（不影響第一、二階段的暴露值）
        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = false;
        }
        if (_health != null)
        {
            _health.OnBossDefeated += HandleBossDefeated;
            _health.OnBossHpChanged += HandleBossHpChanged;
        }

        // 第一、二階段看不到、碰不到 BOSS（進入第三階段 BeginIntro 時才出現）
        if (_hiddenUntilIntro && _state == BossState.Inactive)
        {
            SetHidden(true);
        }

        if (GetComponent<BossVisualFeedback>() == null)
        {
            gameObject.AddComponent<BossVisualFeedback>();
        }
    }

    private void OnEnable()
    {
        SmokerNPC.OnAnySnuffed += HandleSmokerSnuffed;
    }

    private void OnDisable()
    {
        SmokerNPC.OnAnySnuffed -= HandleSmokerSnuffed;
    }

    private void OnDestroy()
    {
        if (_health != null)
        {
            _health.OnBossDefeated -= HandleBossDefeated;
            _health.OnBossHpChanged -= HandleBossHpChanged;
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

        // 暫停選單、「暫停計時」期間狀態計時、移動都停
        GameManager gameManager = GameManager.Instance;
        bool canAct = gameManager == null || (gameManager.State == GameState.Playing && !gameManager.IsTimerPaused);
        if (!canAct)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        switch (_state)
        {
            case BossState.Ground:
                UpdateGround(deltaTime);
                break;
            case BossState.Sky:
                UpdateSky(deltaTime);
                break;
            case BossState.Final:
                UpdateFinal(deltaTime);
                break;
        }

        if (_state == BossState.Ground || _state == BossState.Sky || _state == BossState.Final)
        {
            UpdateHeight(deltaTime);
        }
    }

    /// <summary>【只給 PhaseManager】開始登場（狀態變成 Intro）。這時 BOSS 還不攻擊、不受傷。</summary>
    public void BeginIntro()
    {
        if (_state != BossState.Inactive)
        {
            Debug.LogWarning("[BossController] 目前是 " + _state + "，只有 Inactive 時能開始登場，已忽略。", this);
            return;
        }
        SetState(BossState.Intro);
    }

    /// <summary>
    /// 【只給 PhaseManager】登場動畫結束（或被跳過、沒有登場動畫）後開始戰鬥（3.0 沒有規則視窗）：移到地面位置、開始冒煙、任務提示「捏熄吸菸者的菸，打倒大煙怪！」，
    /// 然後從地面起飛到天上（A16：開打先在天上）。只在 Intro 狀態有效。
    /// </summary>
    public void StartFight()
    {
        if (_state != BossState.Intro)
        {
            Debug.LogWarning("[BossController] 目前是 " + _state + "，只有 Intro 時能開始戰鬥，已忽略。", this);
            return;
        }

        _groundPosition = _groundPoint != null ? _groundPoint.position : transform.position;
        _currentHeight = 0f;
        _targetHeight = 0f;
        ApplyHeight();
        RefreshMoveArea(); // A28：開戰時算一次移動範圍
        _homePosition = _groundPosition; // A28：降落時要飛回這裡
        ResetBreadcrumbs();

        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = true;
        }
        TaskHint.SetTask(BossHintSource, _fightHint);

        RefreshSizeLevel();
        EnterSky();
    }

    /// <summary>
    /// 【只給 A 的 DevTools】立刻切換地面／天上（重新開始那個狀態的倒數）。只在地面、天上時有效，需要 devMode。
    /// </summary>
    public void DevToggleSkyGround()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && !gameManager.DevMode)
        {
            return;
        }

        if (_state == BossState.Ground)
        {
            EnterSky();
        }
        else if (_state == BossState.Sky)
        {
            BeginLanding(); // A28：先飛回原點再降落
        }
        else
        {
            Debug.Log("[BossController] 目前是 " + _state + "，只有地面、天上可以切換。", this);
        }
    }

    /// <summary>進入天上：狀態立刻變成 Sky（近戰打不到），用 _flyDuration 秒飛到目前等級的高度。</summary>
    private void EnterSky()
    {
        StopSkyMovement(); // A28：起飛後重新挑目標點
        _stateTimeRemaining = _skyDuration;
        MoveToHeight(GetLevelValue(_skyHeights, _sizeLevel, 0f));
        SetState(BossState.Sky);
    }

    /// <summary>進入地面：狀態立刻變成 Ground，用 _flyDuration 秒在目前位置降到地面（A28：不飛回原點、不走動）。</summary>
    private void EnterGround()
    {
        StopSkyMovement();
        _stateTimeRemaining = _groundDuration;
        MoveToHeight(0f);
        SetState(BossState.Ground);
    }

    /// <summary>地面：轉向玩家；停留時間到就起飛。吐菸圈由 BossAttack 依狀態處理。</summary>
    private void UpdateGround(float deltaTime)
    {
        FacePlayer(deltaTime);

        _stateTimeRemaining -= deltaTime;
        if (_stateTimeRemaining <= 0f)
        {
            EnterSky();
        }
    }

    /// <summary>
    /// 天上：在範圍內飛（A28）；平常面向飛行方向，發射菸圈前才轉向玩家；停留時間到就降落。
    /// 高度等級改變時由 HandleBossHpChanged 換高度。
    /// </summary>
    private void UpdateSky(float deltaTime)
    {
        if (_isReturningHome)
        {
            UpdateReturnHome(deltaTime); // 時間已到、正在回原點：到了才降落
        }
        else
        {
            UpdateSkyMovement(deltaTime);
        }

        bool aboutToFire = _attack != null && _attack.SmokeRingCooldownRemaining <= _faceBeforeFireSeconds;
        if (aboutToFire || _moveDirection.sqrMagnitude < 0.0001f)
        {
            FacePlayer(deltaTime);
        }
        else
        {
            FaceDirection(_moveDirection, deltaTime);
        }

        if (_isReturningHome)
        {
            return;
        }

        _stateTimeRemaining -= deltaTime;
        if (_stateTimeRemaining <= 0f)
        {
            BeginLanding();
        }
    }

    /// <summary>
    /// 最終局面（菸全部捏熄）：先飛回原點（A28），之後永久在地面、轉向玩家。不回血（BossHealth）、物理攻擊（BossAttack）。
    /// </summary>
    private void UpdateFinal(float deltaTime)
    {
        if (_isReturningHome)
        {
            UpdateReturnHome(deltaTime);
            FaceDirection(_moveDirection, deltaTime); // Final 不吐菸圈，回程面向飛行方向
            return;
        }
        FacePlayer(deltaTime);
    }

    /// <summary>
    /// 有人被捏熄：如果已經沒有人在抽菸（捏熄了最後一位），而且 BOSS 在地面或天上 → 進入最終局面。
    /// 場景裡一開始就沒有吸菸 NPC 時不會進入（只有「捏熄」那一下才會觸發）。
    /// </summary>
    private void HandleSmokerSnuffed(SmokerNPC npc)
    {
        if (Instance != this || SmokerNPC.SmokingCount > 0)
        {
            return;
        }
        if (_state != BossState.Ground && _state != BossState.Sky)
        {
            return;
        }
        EnterFinal();
    }

    /// <summary>
    /// 進入最終局面：在天上就立刻用 _flyDuration 秒降到地面；之後永久停在地面、不再切換、不回血、不吐菸圈、改用物理攻擊。
    /// 自己的 7 公尺煙霧停掉（2026-12-22，DECISIONS 3.0-D56：近戰一定要貼身，不該死於躲不掉的暴露值）。任務提示改成「打倒大煙怪！」。
    /// </summary>
    private void EnterFinal()
    {
        StopSkyMovement();
        _stateTimeRemaining = 0f;
        // A28：不在原點就先飛回去（高度維持，到了才降落）；已經在原點就直接降落
        if (!StartReturnHome())
        {
            MoveToHeight(0f);
        }
        // 菸都捏熄了，BOSS 不再冒煙：暴露值改為自然下降，最後近戰的威脅只剩揮拳（3.0-D56）
        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = false;
        }
        TaskHint.SetTask(BossHintSource, _finalHint);
        SetState(BossState.Final);
    }

    /// <summary>設定要去的高度，並算出移動速度（不管距離多遠都花 _flyDuration 秒）。</summary>
    private void MoveToHeight(float height)
    {
        _targetHeight = Mathf.Max(0f, height);
        float distance = Mathf.Abs(_targetHeight - _currentHeight);
        _verticalSpeed = distance / Mathf.Max(0.01f, _flyDuration);
    }

    private void UpdateHeight(float deltaTime)
    {
        if (Mathf.Approximately(_currentHeight, _targetHeight))
        {
            return;
        }
        _currentHeight = Mathf.MoveTowards(_currentHeight, _targetHeight, _verticalSpeed * deltaTime);
        ApplyHeight();
    }

    /// <summary>根物件放在地面位置的正上方 _currentHeight 公尺。</summary>
    private void ApplyHeight()
    {
        transform.position = _groundPosition + Vector3.up * _currentHeight;
    }

    /// <summary>水平轉向玩家（最多每秒 _turnSpeed 度）。地面、天上（發射前）、Final 使用。</summary>
    private void FacePlayer(float deltaTime)
    {
        Transform player = FindPlayer();
        if (player == null)
        {
            return;
        }
        FaceDirection(player.position - transform.position, deltaTime);
    }

    /// <summary>（A28）水平轉向指定方向（最多每秒 _turnSpeed 度）。</summary>
    private void FaceDirection(Vector3 direction, float deltaTime)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion target = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, _turnSpeed * deltaTime);
    }

    private Transform FindPlayer()
    {
        if (_player == null)
        {
            PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null)
            {
                _player = playerHealth.transform;
            }
        }
        return _player;
    }

    // ───────── A28：被打中後退 ─────────

    /// <summary>
    /// （A28）【只給 A 的 HitReaction】BOSS 被打中後退：水平移動 offset（不會穿過建築、不會超出移動範圍），之後停在新位置。
    /// 只在地面、天上、Final 有效。
    /// </summary>
    public void ApplyKnockback(Vector3 offset)
    {
        if (_state != BossState.Ground && _state != BossState.Sky && _state != BossState.Final)
        {
            return;
        }

        offset.y = 0f;
        float distance = offset.magnitude;
        if (distance < 0.0001f)
        {
            return;
        }

        Vector3 direction = offset / distance;
        if (CastObstacle(_groundPosition, direction, distance + ObstacleSkin, out float hitDistance))
        {
            distance = Mathf.Max(0f, hitDistance - ObstacleSkin);
        }

        _groundPosition = ClampToMoveArea(_groundPosition + direction * distance);
        ApplyHeight();
    }

    // ───────── A28：天上飛行 ─────────

    private void UpdateSkyMovement(float deltaTime)
    {
        _skyTargetTimer -= deltaTime;
        Vector3 toTarget = _skyTarget - _groundPosition;
        toTarget.y = 0f;
        if (!_hasSkyTarget || toTarget.magnitude < 0.5f || _skyTargetTimer <= 0f)
        {
            if (!PickSkyTarget())
            {
                _moveDirection = Vector3.zero;
                return; // 找不到可以去的點：停在原地，下一幀再找
            }
            toTarget = _skyTarget - _groundPosition;
            toTarget.y = 0f;
        }

        float distance = toTarget.magnitude;
        if (distance < 0.0001f)
        {
            return;
        }

        Vector3 direction = toTarget / distance;
        float step = Mathf.Min(_skyMoveSpeed * deltaTime, distance);

        // 撞到建築：不穿過，換一個方向
        if (CastObstacle(_groundPosition, direction, step + ObstacleSkin, out _))
        {
            _lastMoveBlocked = true;
            _hasSkyTarget = false;
            _moveDirection = Vector3.zero;
            return;
        }

        _lastMoveBlocked = false;
        _moveDirection = direction;
        _groundPosition = ClampToMoveArea(_groundPosition + direction * step);
        ApplyHeight();
    }

    private void StopSkyMovement()
    {
        _isReturningHome = false;
        _returnWaypoint = -1;
        _hasSkyTarget = false;
        _moveDirection = Vector3.zero;
        _lastMoveBlocked = false;
    }

    // ───────── A28：飛回原點 ─────────

    /// <summary>天上時間到（或 G 鍵）：不在原點就先飛回去（維持天上狀態），已經在原點就直接進入地面。</summary>
    private void BeginLanding()
    {
        if (!StartReturnHome())
        {
            EnterGround();
        }
    }

    /// <summary>開始飛回原點。已經在原點附近時回傳 false（不用飛）。</summary>
    private bool StartReturnHome()
    {
        if (HorizontalDistance(_groundPosition, _homePosition) < 0.5f)
        {
            _groundPosition = new Vector3(_homePosition.x, _groundPosition.y, _homePosition.z);
            ApplyHeight();
            return false;
        }

        _hasSkyTarget = false;
        _isReturningHome = true;
        _returnWaypoint = -1;
        _returnForceThrough = false;
        return true;
    }

    /// <summary>
    /// 照原路回原點：從「最接近原點、直線過得去」的經過點開始走，一路走到第 0 個（原點）。
    /// 完全回不去時那一段直接穿過去，並在 Console 印警告。到了原點：天上 → 進入地面；Final → 降落。
    /// </summary>
    private void UpdateReturnHome(float deltaTime)
    {
        if (_returnWaypoint < 0 && !SelectReturnWaypoint())
        {
            return;
        }

        Vector3 waypoint = _breadcrumbs[_returnWaypoint];
        Vector3 toWaypoint = waypoint - _groundPosition;
        toWaypoint.y = 0f;
        float distance = toWaypoint.magnitude;

        if (distance > 0.05f)
        {
            Vector3 direction = toWaypoint / distance;
            float step = Mathf.Min(_returnSpeed * deltaTime, distance);
            if (!_returnForceThrough && CastObstacle(_groundPosition, direction, step + ObstacleSkin, out _))
            {
                // 路上被擋（例如被打退偏離原路）：下一幀重新挑經過點
                _returnWaypoint = -1;
                _moveDirection = Vector3.zero;
                return;
            }

            _moveDirection = direction;
            _groundPosition += direction * step;
            ApplyHeight();
            if (step < distance)
            {
                return;
            }
        }

        // 到達這個經過點
        _groundPosition = new Vector3(waypoint.x, _groundPosition.y, waypoint.z);
        ApplyHeight();
        if (_returnWaypoint > 0)
        {
            // 後面的點已經走過了，刪掉，繼續往原點走
            _breadcrumbs.RemoveRange(_returnWaypoint, _breadcrumbs.Count - _returnWaypoint);
            _returnWaypoint = -1;
            return;
        }

        FinishReturnHome();
    }

    /// <summary>挑回程的下一個經過點：索引越小越接近原點，挑第一個直線過得去的。都不行就直接穿過去回原點。</summary>
    private bool SelectReturnWaypoint()
    {
        if (_breadcrumbs.Count == 0)
        {
            ResetBreadcrumbs();
        }

        for (int i = 0; i < _breadcrumbs.Count; i++)
        {
            Vector3 toPoint = _breadcrumbs[i] - _groundPosition;
            toPoint.y = 0f;
            float distance = toPoint.magnitude;
            if (distance < 0.05f || !CastObstacle(_groundPosition, toPoint / distance, distance, out _))
            {
                _returnWaypoint = i;
                _returnForceThrough = false;
                return true;
            }
        }

        Debug.LogWarning("[BossController] 回原點的路都被擋住，這一段直接穿過去。", this);
        _breadcrumbs.RemoveRange(1, _breadcrumbs.Count - 1);
        _returnWaypoint = 0;
        _returnForceThrough = true;
        return true;
    }

    private void FinishReturnHome()
    {
        _isReturningHome = false;
        _returnWaypoint = -1;
        _returnForceThrough = false;
        _moveDirection = Vector3.zero;
        ResetBreadcrumbs();

        if (_state == BossState.Sky)
        {
            EnterGround();
        }
        else if (_state == BossState.Final)
        {
            MoveToHeight(0f);
        }
    }

    /// <summary>經過點只剩原點。</summary>
    private void ResetBreadcrumbs()
    {
        _breadcrumbs.Clear();
        _breadcrumbs.Add(_homePosition);
    }

    /// <summary>記下一段新直線的起點（天上換方向時）。太多時刪掉最舊的（原點保留）。</summary>
    private void AddBreadcrumb(Vector3 position)
    {
        if (_breadcrumbs.Count > 0 && HorizontalDistance(_breadcrumbs[_breadcrumbs.Count - 1], position) < 0.5f)
        {
            return;
        }
        if (_breadcrumbs.Count >= MaxBreadcrumbs)
        {
            _breadcrumbs.RemoveAt(1);
        }
        _breadcrumbs.Add(position);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }

    /// <summary>在移動範圍內、離玩家 _skyTargetRadiusAroundPlayer 公尺內，挑一個路上沒有建築擋住的點。</summary>
    private bool PickSkyTarget()
    {
        if (!_hasMoveArea)
        {
            RefreshMoveArea();
        }

        Transform player = FindPlayer();
        Vector3 center = player != null ? player.position : _groundPosition;
        Vector3 blockedDirection = _lastMoveBlocked ? transform.forward : Vector3.zero;

        for (int attempt = 0; attempt < 16; attempt++)
        {
            Vector2 random = UnityEngine.Random.insideUnitCircle * _skyTargetRadiusAroundPlayer;
            Vector3 candidate = ClampToMoveArea(new Vector3(center.x + random.x, _groundPosition.y, center.z + random.y));

            Vector3 toCandidate = candidate - _groundPosition;
            toCandidate.y = 0f;
            float distance = toCandidate.magnitude;
            // 前半的嘗試要求夠遠；都找不到時放寬
            if (distance < (attempt < 8 ? _skyTargetMinDistance : 1f))
            {
                continue;
            }

            Vector3 direction = toCandidate / distance;
            // 剛撞到：前半的嘗試避開原本的方向
            if (attempt < 8 && blockedDirection != Vector3.zero && Vector3.Dot(direction, blockedDirection) > 0.5f)
            {
                continue;
            }
            if (CastObstacle(_groundPosition, direction, distance, out _))
            {
                continue;
            }

            _skyTarget = candidate;
            _hasSkyTarget = true;
            _skyTargetTimer = _skyRetargetSeconds;
            AddBreadcrumb(_groundPosition); // A28：這段直線的起點，回程照原路走
            return true;
        }

        _hasSkyTarget = false;
        return false;
    }

    // ───────── A28：移動範圍 ─────────

    /// <summary>算移動範圍：PlayAreaWalls（或 Inspector 指定）裡所有碰撞體圍出的長方形往內縮；找不到就用開戰位置周圍的圓。</summary>
    private void RefreshMoveArea()
    {
        Transform root = _moveAreaRoot;
        if (root == null)
        {
            GameObject found = GameObject.Find("PlayAreaWalls");
            root = found != null ? found.transform : null;
        }

        if (root != null)
        {
            Collider[] colliders = root.GetComponentsInChildren<Collider>();
            if (colliders.Length > 0)
            {
                Bounds bounds = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++)
                {
                    bounds.Encapsulate(colliders[i].bounds);
                }

                _moveAreaMin = new Vector2(bounds.min.x + _moveAreaMargin, bounds.min.z + _moveAreaMargin);
                _moveAreaMax = new Vector2(bounds.max.x - _moveAreaMargin, bounds.max.z - _moveAreaMargin);
                if (_moveAreaMin.x < _moveAreaMax.x && _moveAreaMin.y < _moveAreaMax.y)
                {
                    _hasMoveArea = true;
                    _moveAreaIsCircle = false;
                    _moveAreaSource = root.name + "（X " + _moveAreaMin.x.ToString("F0") + "～" + _moveAreaMax.x.ToString("F0")
                                      + "，Z " + _moveAreaMin.y.ToString("F0") + "～" + _moveAreaMax.y.ToString("F0") + "）";
                    return;
                }
                Debug.LogWarning("[BossController] " + root.name + " 往內縮 " + _moveAreaMargin + " 公尺後沒有空間，改用半徑 " + _fallbackAreaRadius + " 公尺。", this);
            }
        }

        _hasMoveArea = true;
        _moveAreaIsCircle = true;
        _moveAreaCenter = _groundPosition;
        _moveAreaSource = "找不到 PlayAreaWalls，用開戰位置半徑 " + _fallbackAreaRadius.ToString("F0") + " 公尺";
    }

    /// <summary>把水平位置限制在移動範圍內（高度不變）。</summary>
    private Vector3 ClampToMoveArea(Vector3 position)
    {
        if (!_hasMoveArea)
        {
            RefreshMoveArea();
        }

        if (_moveAreaIsCircle)
        {
            Vector3 offset = position - _moveAreaCenter;
            offset.y = 0f;
            if (offset.magnitude > _fallbackAreaRadius)
            {
                offset = offset.normalized * _fallbackAreaRadius;
            }
            return new Vector3(_moveAreaCenter.x + offset.x, position.y, _moveAreaCenter.z + offset.z);
        }

        return new Vector3(
            Mathf.Clamp(position.x, _moveAreaMin.x, _moveAreaMax.x),
            position.y,
            Mathf.Clamp(position.z, _moveAreaMin.y, _moveAreaMax.y));
    }

    // ───────── A28：障礙物 ─────────

    /// <summary>
    /// 從 groundPosition 往 direction 移動 distance 會不會撞到建築。
    /// 用一根「從離地 _obstacleIgnoreBelow 公尺到 BOSS 頭頂」的膠囊去掃，所以 BOSS 不會從建築上方飛過去，降落的地方一定是空地。
    /// </summary>
    private bool CastObstacle(Vector3 groundPosition, Vector3 direction, float distance, out float hitDistance)
    {
        hitDistance = distance;
        GetObstacleCapsule(groundPosition, out Vector3 bottom, out Vector3 top, out float radius);

        int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, direction, _obstacleHits, distance,
                                                _obstacleMask, QueryTriggerInteraction.Ignore);
        bool blocked = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _obstacleHits[i];
            // distance 0 = 一開始就重疊（例如被推進去）：不算，免得永遠卡住
            if (hit.distance <= 0f || IsIgnoredObstacle(hit.collider))
            {
                continue;
            }
            if (hit.distance < hitDistance)
            {
                hitDistance = hit.distance;
                blocked = true;
            }
        }
        return blocked;
    }

    /// <summary>障礙物膠囊：半徑 = BOSS 碰撞體半徑；底部離地 _obstacleIgnoreBelow 公尺，頂部到 BOSS 碰撞體頂端。</summary>
    private void GetObstacleCapsule(Vector3 groundPosition, out Vector3 bottom, out Vector3 top, out float radius)
    {
        radius = 1.5f;
        float topHeight = _currentHeight + 4f;
        if (_collider != null)
        {
            radius = Mathf.Max(0.1f, _collider.radius);
            topHeight = _currentHeight + _collider.center.y + _collider.height * 0.5f;
        }

        float bottomCenter = _obstacleIgnoreBelow + radius;
        float topCenter = Mathf.Max(bottomCenter, topHeight - radius);
        bottom = groundPosition + Vector3.up * bottomCenter;
        top = groundPosition + Vector3.up * topCenter;
    }

    /// <summary>自己、玩家、菸怪、NPC（有 CharacterController 的）、吸菸 NPC 都不算障礙物。</summary>
    private bool IsIgnoredObstacle(Collider other)
    {
        if (other == null || other.transform.IsChildOf(transform))
        {
            return true;
        }
        return other.GetComponentInParent<CharacterController>() != null
               || other.GetComponentInParent<PlayerHealth>() != null
               || other.GetComponentInParent<SmokerNPC>() != null
               || other.GetComponentInParent<IHittable>() != null;
    }

    /// <summary>血量改變（受傷、回血）→ 重新算體型等級。</summary>
    private void HandleBossHpChanged(float current, float max)
    {
        if (_state == BossState.Defeated)
        {
            return;
        }
        RefreshSizeLevel();
    }

    /// <summary>
    /// 依目前血量算等級：> 75% 第 0 級、> 50% 第 1 級、> 25% 第 2 級、其他第 3 級。
    /// 等級改變時：縮放碰撞體與發射點、在天上就換高度、觸發 OnSizeLevelChanged。
    /// </summary>
    private void RefreshSizeLevel()
    {
        if (_health == null || _health.MaxHp <= 0f)
        {
            return;
        }

        float ratio = _health.CurrentHp / _health.MaxHp;
        int level;
        if (ratio > 0.75f)
        {
            level = 0;
        }
        else if (ratio > 0.5f)
        {
            level = 1;
        }
        else if (ratio > 0.25f)
        {
            level = 2;
        }
        else
        {
            level = 3;
        }

        if (level == _sizeLevel)
        {
            return;
        }

        _sizeLevel = level;
        ApplySizeScale();
        if (_state == BossState.Sky)
        {
            MoveToHeight(GetLevelValue(_skyHeights, _sizeLevel, 0f));
        }

        Debug.Log("[BossController] 體型等級：" + _sizeLevel + "（高度 " + GetLevelValue(_skyHeights, _sizeLevel, 0f)
                  + " 公尺、體型 " + SizeScale + "）", this);
        OnSizeLevelChanged?.Invoke(_sizeLevel);
    }

    /// <summary>碰撞體（噴霧、近戰打得到的範圍）與菸圈發射點跟著體型縮放；根物件本身不縮放（外觀由 B 縮放）。</summary>
    private void ApplySizeScale()
    {
        float scale = SizeScale;
        if (_collider != null)
        {
            _collider.radius = _baseColliderRadius * scale;
            _collider.height = _baseColliderHeight * scale;
            _collider.center = _baseColliderCenter * scale;
        }
        if (_ringMuzzle != null)
        {
            _ringMuzzle.localPosition = _baseMuzzleLocalPosition * scale;
        }
    }

    private static float GetLevelValue(float[] values, int level, float fallback)
    {
        if (values == null || values.Length == 0)
        {
            return fallback;
        }
        return values[Mathf.Clamp(level, 0, values.Length - 1)];
    }

    /// <summary>
    /// 血量歸零：停止所有攻擊、清掉場上菸圈與煙霧區、停止冒煙、狀態 Defeated，最後通知 GameManager（淨化 100%、停止用時 → 結局）。
    /// </summary>
    private void HandleBossDefeated()
    {
        if (_state == BossState.Defeated)
        {
            return;
        }

        if (_attack != null)
        {
            _attack.StopAndClearAll();
        }
        if (_smokeSource != null)
        {
            _smokeSource.IsEmitting = false;
        }
        TaskHint.ClearTask(BossHintSource);
        _stateTimeRemaining = 0f;
        _targetHeight = _currentHeight; // 停在原地（倒下的演出由 B 的結局處理）
        StopSkyMovement(); // A28：回原點途中被打倒也停下
        SetState(BossState.Defeated);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.NotifyBossDefeated();
        }
        else
        {
            Debug.LogWarning("[BossController] 場景裡沒有 GameManager，打倒 BOSS 後不會結算。", this);
        }
    }

    private void SetState(BossState state)
    {
        if (_state == state)
        {
            return;
        }

        _state = state;
        Debug.Log("[BossController] BOSS 狀態：" + state, this);
        if (state != BossState.Inactive)
        {
            SetHidden(false); // 開始登場就出現
        }
        OnStateChanged?.Invoke(state);
    }

    /// <summary>藏起來／出現：開關 BOSS 自己和所有子物件的外觀（Renderer）與碰撞體。</summary>
    private void SetHidden(bool hidden)
    {
        if (_isHidden == hidden)
        {
            return;
        }
        _isHidden = hidden;

        if (hidden)
        {
            _hiddenRenderers.Clear();
            _hiddenColliders.Clear();
            foreach (Renderer bodyRenderer in GetComponentsInChildren<Renderer>(true))
            {
                if (bodyRenderer.enabled)
                {
                    bodyRenderer.enabled = false;
                    _hiddenRenderers.Add(bodyRenderer);
                }
            }
            foreach (Collider bodyCollider in GetComponentsInChildren<Collider>(true))
            {
                if (bodyCollider.enabled)
                {
                    bodyCollider.enabled = false;
                    _hiddenColliders.Add(bodyCollider);
                }
            }
            return;
        }

        foreach (Renderer bodyRenderer in _hiddenRenderers)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = true;
            }
        }
        foreach (Collider bodyCollider in _hiddenColliders)
        {
            if (bodyCollider != null)
            {
                bodyCollider.enabled = true;
            }
        }
        _hiddenRenderers.Clear();
        _hiddenColliders.Clear();
    }

    private void OnValidate()
    {
        _groundDuration = Mathf.Max(0.1f, _groundDuration);
        _skyDuration = Mathf.Max(0.1f, _skyDuration);
        _flyDuration = Mathf.Max(0.01f, _flyDuration);
        _turnSpeed = Mathf.Max(0f, _turnSpeed);
        _moveAreaMargin = Mathf.Max(0f, _moveAreaMargin);
        _fallbackAreaRadius = Mathf.Max(1f, _fallbackAreaRadius);
        _skyMoveSpeed = Mathf.Max(0f, _skyMoveSpeed);
        _skyTargetRadiusAroundPlayer = Mathf.Max(1f, _skyTargetRadiusAroundPlayer);
        _skyTargetMinDistance = Mathf.Max(0f, _skyTargetMinDistance);
        _skyRetargetSeconds = Mathf.Max(0.5f, _skyRetargetSeconds);
        _faceBeforeFireSeconds = Mathf.Max(0f, _faceBeforeFireSeconds);
        _returnSpeed = Mathf.Max(0.1f, _returnSpeed);
        _obstacleIgnoreBelow = Mathf.Max(0f, _obstacleIgnoreBelow);
        if (_skyHeights == null || _skyHeights.Length != LevelCount || _sizeScales == null || _sizeScales.Length != LevelCount)
        {
            Debug.LogWarning("[BossController] 天上高度與體型都要剛好 4 級。", this);
        }
        if (string.IsNullOrEmpty(_fightHint) || string.IsNullOrEmpty(_finalHint))
        {
            Debug.LogWarning("[BossController] 任務提示文字是空的。", this);
        }
    }
}
