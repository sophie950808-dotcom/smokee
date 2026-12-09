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
            EnterGround();
        }
        else
        {
            Debug.Log("[BossController] 目前是 " + _state + "，只有地面、天上可以切換。", this);
        }
    }

    /// <summary>進入天上：狀態立刻變成 Sky（近戰打不到），用 _flyDuration 秒飛到目前等級的高度。</summary>
    private void EnterSky()
    {
        _stateTimeRemaining = _skyDuration;
        MoveToHeight(GetLevelValue(_skyHeights, _sizeLevel, 0f));
        SetState(BossState.Sky);
    }

    /// <summary>進入地面：狀態立刻變成 Ground，用 _flyDuration 秒降到地面。</summary>
    private void EnterGround()
    {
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

    /// <summary>天上：轉向玩家；停留時間到就降落。高度等級改變時由 HandleBossHpChanged 換高度。</summary>
    private void UpdateSky(float deltaTime)
    {
        FacePlayer(deltaTime);

        _stateTimeRemaining -= deltaTime;
        if (_stateTimeRemaining <= 0f)
        {
            EnterGround();
        }
    }

    /// <summary>最終局面（菸全部捏熄）：永久在地面、轉向玩家。不回血（BossHealth）、物理攻擊（BossAttack）。</summary>
    private void UpdateFinal(float deltaTime)
    {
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
    /// 自己的 7 公尺煙霧保留。任務提示改成「打倒大煙怪！」。
    /// </summary>
    private void EnterFinal()
    {
        _stateTimeRemaining = 0f;
        MoveToHeight(0f);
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

    /// <summary>水平轉向玩家（最多每秒 _turnSpeed 度）。地面、天上、Final 使用。</summary>
    private void FacePlayer(float deltaTime)
    {
        if (_player == null)
        {
            PlayerHealth playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth == null)
            {
                return;
            }
            _player = playerHealth.transform;
        }

        Vector3 toPlayer = _player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion target = Quaternion.LookRotation(toPlayer);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, _turnSpeed * deltaTime);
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
