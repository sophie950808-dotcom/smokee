using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// （3.0）第三階段動態提示的導演：判斷「什麼時候該出哪一則提示」，用 OnHintRequested 通知 C 的 DynamicHintUI。
/// 提示文字、位置、秒數放在 C 的資料（DynamicHintData）；次數、冷卻、門檻放在這裡的 Inspector。
/// 只決定「要不要送出」，排隊（一次一則）由 C 的 DynamicHintUI 負責。
/// 掛在 GameManager 物件上。重新挑戰時重新載入場景，紀錄自然清空 → 全部重播（DECISIONS 3.0-D12）。
/// 規格見 docs/INTERFACES.md 第 28 節。
/// 【A29 完成】
/// </summary>
public class BossHintDirector : MonoBehaviour
{
    /// <summary>一種提示的次數與冷卻設定（Inspector 列表的一列）。</summary>
    [Serializable]
    public class HintRule
    {
        [Tooltip("提示編號")]
        [SerializeField] private BossHintId _id;

        [Tooltip("一場 BOSS 戰最多出現幾次（0 = 不限次數）")]
        [SerializeField] private int _maxCount = 1;

        [Tooltip("出現一次後，要隔幾秒才能再出現（中斷、暫停時不計時）")]
        [SerializeField] private float _cooldown;

        /// <summary>提示編號。</summary>
        public BossHintId Id => _id;

        /// <summary>一場最多幾次（0 = 不限）。</summary>
        public int MaxCount => _maxCount;

        /// <summary>冷卻秒數。</summary>
        public float Cooldown => _cooldown;

        /// <summary>建立一列預設設定（Unity 序列化用）。</summary>
        public HintRule()
        {
        }

        /// <summary>建立一列設定。</summary>
        public HintRule(BossHintId id, int maxCount, float cooldown)
        {
            _id = id;
            _maxCount = maxCount;
            _cooldown = cooldown;
        }

        /// <summary>【只給 OnValidate】把不合理的數值修正回來。</summary>
        public void Clamp()
        {
            _maxCount = Mathf.Max(0, _maxCount);
            _cooldown = Mathf.Max(0f, _cooldown);
        }
    }

    [Header("每種提示的次數與冷卻（A29，DECISIONS 3.0-D29）")]
    [Tooltip("每一列是一種提示。列表裡沒有的提示，當作「最多 1 次、沒有冷卻」")]
    [SerializeField] private List<HintRule> _rules = CreateDefaultRules();

    [Header("觸發門檻")]
    [Tooltip("開戰後幾秒出現開戰橫幅（中斷、暫停時不計時）")]
    [SerializeField] private float _battleStartDelay = 1f;

    [Tooltip("「煙霧太濃」：玩家周圍幾公尺內")]
    [SerializeField] private float _denseRadius = 15f;

    [Tooltip("「煙霧太濃」：範圍內幾個煙霧區以上")]
    [SerializeField] private int _denseCount = 3;

    [Tooltip("「生命值過低」：HP 低於最大值的多少（0.5 = 50%）")]
    [Range(0f, 1f)]
    [SerializeField] private float _lowHpRatio = 0.5f;

    [Tooltip("每隔幾秒檢查一次 HP 與煙霧區")]
    [SerializeField] private float _stateCheckInterval = 0.25f;

    [Header("參考（沒拖會自動尋找）")]
    [Tooltip("玩家的 PlayerHealth（位置也用它的物件）")]
    [SerializeField] private PlayerHealth _playerHealth;

    /// <summary>場景中唯一的提示導演。</summary>
    public static BossHintDirector Instance { get; private set; }

    /// <summary>要顯示某則動態提示時觸發。參數：提示編號。C 的 DynamicHintUI 監聽（排隊由 C 處理）。</summary>
    public event Action<BossHintId> OnHintRequested;

    /// <summary>
    /// 玩家 2 公尺內（水平）最近的「還在抽菸」的 NPC 改變時觸發；離開時參數是 null。
    /// QTE 進行中、中斷、暫停、BOSS 戰以外都是 null。C 在 NPC 頭上顯示「[E] 連打熄菸」。
    /// </summary>
    public event Action<SmokerNPC> OnNearbySmokerChanged;

    /// <summary>BOSS 戰是否進行中（開戰之後、BOSS 被打倒或遊戲結束之前）。</summary>
    public bool IsFightActive => _isFightActive;

    private readonly Dictionary<BossHintId, int> _shownCounts = new Dictionary<BossHintId, int>();
    private readonly Dictionary<BossHintId, float> _cooldowns = new Dictionary<BossHintId, float>();
    private readonly List<BossHintId> _cooldownKeys = new List<BossHintId>();

    private bool _isFightActive;
    private bool _battleStartPending;
    private float _battleStartTimer;
    private float _stateCheckTimer;
    private SmokerNPC _nearbySmoker;

    private PhaseManager _phaseManager;
    private BossController _bossController;
    private BossHealth _bossHealth;
    private GameManager _gameManager;

    /// <summary>每次進入 Play 時先清掉 static 的 Instance。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private static List<HintRule> CreateDefaultRules()
    {
        return new List<HintRule>
        {
            new HintRule(BossHintId.BattleStart, 1, 0f),
            new HintRule(BossHintId.AttackWhileSmoking, 3, 5f),
            new HintRule(BossHintId.BossLanded, 1, 0f),
            new HintRule(BossHintId.HitBySmokeRing, 1, 5f),
            new HintRule(BossHintId.SmokeZonesDense, 1, 0f),
            new HintRule(BossHintId.LowHp, 1, 0f),
            new HintRule(BossHintId.AllSnuffed, 1, 0f),
        };
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[BossHintDirector] 場景中有超過一個 BossHintDirector，請只保留一個。", this);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (Instance != this)
        {
            return;
        }

        if (_playerHealth == null)
        {
            _playerHealth = FindFirstObjectByType<PlayerHealth>();
        }
        _gameManager = GameManager.Instance;
        _phaseManager = PhaseManager.Instance;
        _bossController = BossController.Instance;
        _bossHealth = BossHealth.Instance;

        if (_phaseManager != null) _phaseManager.OnBossFightStarted += HandleBossFightStarted;
        if (_bossController != null) _bossController.OnStateChanged += HandleBossStateChanged;
        if (_bossHealth != null)
        {
            _bossHealth.OnBossDamaged += HandleBossDamaged;
            _bossHealth.OnBossDefeated += HandleBossDefeated;
        }
        if (_playerHealth != null) _playerHealth.OnDamaged += HandlePlayerDamaged;
        if (_gameManager != null) _gameManager.OnGameEnded += HandleGameEnded;
        SmokerNPC.OnAnySnuffed += HandleSmokerSnuffed;

        if (_phaseManager == null || _bossController == null || _bossHealth == null || _playerHealth == null || _gameManager == null)
        {
            Debug.LogWarning("[BossHintDirector] 找不到 PhaseManager／BossController／BossHealth／PlayerHealth／GameManager 其中之一，部分提示不會出現。", this);
        }
    }

    private void OnDestroy()
    {
        if (_phaseManager != null) _phaseManager.OnBossFightStarted -= HandleBossFightStarted;
        if (_bossController != null) _bossController.OnStateChanged -= HandleBossStateChanged;
        if (_bossHealth != null)
        {
            _bossHealth.OnBossDamaged -= HandleBossDamaged;
            _bossHealth.OnBossDefeated -= HandleBossDefeated;
        }
        if (_playerHealth != null) _playerHealth.OnDamaged -= HandlePlayerDamaged;
        if (_gameManager != null) _gameManager.OnGameEnded -= HandleGameEnded;
        SmokerNPC.OnAnySnuffed -= HandleSmokerSnuffed;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnValidate()
    {
        if (_rules != null)
        {
            foreach (HintRule rule in _rules)
            {
                rule?.Clamp();
            }
        }
        _battleStartDelay = Mathf.Max(0f, _battleStartDelay);
        _denseRadius = Mathf.Max(0f, _denseRadius);
        _denseCount = Mathf.Max(1, _denseCount);
        _stateCheckInterval = Mathf.Max(0.05f, _stateCheckInterval);
    }

    // ───────────── 每幀 ─────────────

    private void Update()
    {
        if (Instance != this)
        {
            return;
        }

        if (!_isFightActive)
        {
            SetNearbySmoker(null);
            return;
        }

        // 中斷、Esc 暫停：冷卻與開戰延遲都停，也不顯示靠近提示
        if (IsTimeStopped())
        {
            SetNearbySmoker(null);
            return;
        }

        float dt = Time.deltaTime;
        TickCooldowns(dt);

        if (_battleStartPending)
        {
            _battleStartTimer -= dt;
            if (_battleStartTimer <= 0f && CanSendNow())
            {
                _battleStartPending = false;
                TryRequest(BossHintId.BattleStart);
            }
        }

        _stateCheckTimer -= dt;
        if (_stateCheckTimer <= 0f)
        {
            _stateCheckTimer = _stateCheckInterval;
            CheckStateHints();
        }

        // QTE 進行中先把「[E] 連打熄菸」藏起來（畫面已經有進度條）
        SetNearbySmoker(SmokerNPC.ActiveQte != null ? null : FindNearestSmoker());
    }

    private void TickCooldowns(float dt)
    {
        if (_cooldowns.Count == 0)
        {
            return;
        }
        _cooldownKeys.Clear();
        _cooldownKeys.AddRange(_cooldowns.Keys);
        foreach (BossHintId id in _cooldownKeys)
        {
            float left = _cooldowns[id] - dt;
            if (left <= 0f)
            {
                _cooldowns.Remove(id);
            }
            else
            {
                _cooldowns[id] = left;
            }
        }
    }

    /// <summary>「持續狀態」型的提示：恢復後條件還成立就會出現。</summary>
    private void CheckStateHints()
    {
        if (_playerHealth == null)
        {
            return;
        }

        Inventory inventory = Inventory.Instance;

        // 生命值過低：HP < 50% 而且身上有貼片
        if (_playerHealth.MaxHp > 0f
            && _playerHealth.CurrentHp > 0f
            && _playerHealth.CurrentHp < _playerHealth.MaxHp * _lowHpRatio
            && inventory != null && inventory.GetCount(ItemType.NicotinePatch) > 0)
        {
            TryRequest(BossHintId.LowHp);
        }

        // 煙霧太濃：15 公尺內 3 個以上煙霧區，而且身上有口嚼錠（DECISIONS 3.0-D1：看煙霧區）
        if (inventory != null && inventory.GetCount(ItemType.NicotineGum) > 0
            && ClearableSmoke.CountInRadius(_playerHealth.transform.position, _denseRadius) >= _denseCount)
        {
            TryRequest(BossHintId.SmokeZonesDense);
        }
    }

    private SmokerNPC FindNearestSmoker()
    {
        if (_playerHealth == null)
        {
            return null;
        }

        Vector3 playerPos = _playerHealth.transform.position;
        SmokerNPC nearest = null;
        float nearestDistance = float.MaxValue;
        foreach (SmokerNPC npc in SmokerNPC.All)
        {
            if (npc == null || !npc.IsSmoking || !npc.IsVisible)
            {
                continue;
            }
            Vector3 offset = npc.InteractPoint.position - playerPos;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance <= npc.SnuffDistance && distance < nearestDistance)
            {
                nearest = npc;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    private void SetNearbySmoker(SmokerNPC npc)
    {
        if (_nearbySmoker == npc)
        {
            return;
        }
        _nearbySmoker = npc;
        OnNearbySmokerChanged?.Invoke(npc);
    }

    // ───────────── 事件 ─────────────

    private void HandleBossFightStarted()
    {
        _isFightActive = true;
        _battleStartPending = true;
        _battleStartTimer = _battleStartDelay;
        _stateCheckTimer = 0f;
        Debug.Log("[BossHintDirector] BOSS 戰開始，動態提示開始運作。", this);
    }

    private void HandleBossStateChanged(BossState state)
    {
        switch (state)
        {
            case BossState.Ground:
                TryRequest(BossHintId.BossLanded); // Final 不算降落
                break;
            case BossState.Defeated:
                StopFight();
                break;
        }
    }

    /// <summary>有人被捏熄：還在抽菸的人數變成 0 的那一瞬間 → 「煙霧來源已切斷」。</summary>
    private void HandleSmokerSnuffed(SmokerNPC npc)
    {
        if (SmokerNPC.SmokingCount == 0)
        {
            TryRequest(BossHintId.AllSnuffed);
        }
    }

    private void HandleBossDamaged(float amount, DamageSource source)
    {
        if ((source == DamageSource.PlayerMelee || source == DamageSource.Spray) && SmokerNPC.SmokingCount > 0)
        {
            TryRequest(BossHintId.AttackWhileSmoking);
        }
    }

    private void HandlePlayerDamaged(float amount, DamageSource source)
    {
        // 只算菸圈與菸炮；BOSS 近戰不算（DECISIONS 3.0-D29）
        if (source == DamageSource.SmokeRing || source == DamageSource.SmokeCannon)
        {
            TryRequest(BossHintId.HitBySmokeRing);
        }
    }

    private void HandleBossDefeated()
    {
        StopFight();
    }

    private void HandleGameEnded(ScoreResult result)
    {
        StopFight();
    }

    private void StopFight()
    {
        _isFightActive = false;
        _battleStartPending = false;
        SetNearbySmoker(null);
    }

    // ───────────── 判斷與送出 ─────────────

    /// <summary>中斷或 Esc 暫停中（冷卻也停）。</summary>
    private bool IsTimeStopped()
    {
        GameManager gm = _gameManager != null ? _gameManager : GameManager.Instance;
        return gm != null && (gm.IsInterrupted || gm.State == GameState.Paused);
    }

    /// <summary>現在可不可以送新提示：BOSS 戰中、遊戲進行中、沒有中斷、沒有 QTE。</summary>
    private bool CanSendNow()
    {
        if (!_isFightActive)
        {
            return false;
        }
        GameManager gm = _gameManager != null ? _gameManager : GameManager.Instance;
        if (gm != null && (gm.State != GameState.Playing || gm.IsInterrupted))
        {
            return false;
        }
        return SmokerNPC.ActiveQte == null;
    }

    /// <summary>依次數與冷卻決定要不要送出。不能送的時候直接丟掉，不補（DECISIONS 3.0-D29）。</summary>
    private bool TryRequest(BossHintId id)
    {
        if (!CanSendNow())
        {
            return false;
        }

        HintRule rule = GetRule(id);
        int shown = GetShownCount(id);
        if (rule.MaxCount > 0 && shown >= rule.MaxCount)
        {
            return false;
        }
        if (GetCooldownRemaining(id) > 0f)
        {
            return false;
        }

        Send(id);
        if (rule.Cooldown > 0f)
        {
            _cooldowns[id] = rule.Cooldown;
        }
        return true;
    }

    private void Send(BossHintId id)
    {
        _shownCounts[id] = GetShownCount(id) + 1;
        Debug.Log("[BossHintDirector] 送出提示：" + id + "（第 " + _shownCounts[id] + " 次）", this);
        OnHintRequested?.Invoke(id);
    }

    private HintRule GetRule(BossHintId id)
    {
        if (_rules != null)
        {
            foreach (HintRule rule in _rules)
            {
                if (rule != null && rule.Id == id)
                {
                    return rule;
                }
            }
        }
        return new HintRule(id, 1, 0f);
    }

    // ───────────── 開發者工具 ─────────────

    /// <summary>【開發者工具用】這場 BOSS 戰是否已經顯示過某則提示。</summary>
    public bool HasShown(BossHintId id)
    {
        return GetShownCount(id) > 0;
    }

    /// <summary>【開發者工具用】這場 BOSS 戰某則提示已顯示幾次。</summary>
    public int GetShownCount(BossHintId id)
    {
        return _shownCounts.TryGetValue(id, out int count) ? count : 0;
    }

    /// <summary>【開發者工具用】某則提示一場最多幾次（0 = 不限）。</summary>
    public int GetMaxCount(BossHintId id)
    {
        return GetRule(id).MaxCount;
    }

    /// <summary>【開發者工具用】某則提示的冷卻還剩幾秒（0 = 沒有冷卻）。</summary>
    public float GetCooldownRemaining(BossHintId id)
    {
        return _cooldowns.TryGetValue(id, out float left) ? left : 0f;
    }

    /// <summary>【只給 A 的 DevTools】強制發出一次提示（不管次數與冷卻）。開發者模式關閉時沒有作用。</summary>
    public void DevRequest(BossHintId id)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }

        Send(id);
    }

    /// <summary>【只給 A 的 DevTools】清除這場的提示紀錄（次數、冷卻），模擬開新遊戲。開發者模式關閉時沒有作用。</summary>
    public void DevClearRecord()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null || !gameManager.DevMode)
        {
            return;
        }

        _shownCounts.Clear();
        _cooldowns.Clear();
        Debug.Log("[BossHintDirector] 已清除提示紀錄（開發者按鍵）。", this);
    }
}
