using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// BOSS 的攻擊：地面、天上都吐同一種小菸圈；Final（菸全部捏熄）不吐菸圈，改用物理攻擊。
/// （A14 決定）菸炮取消，改成和菸圈同一種東西：天上發射的菸圈落到地面時留下 3 秒煙霧區（BossSmokeZone，A16-1）。
/// 口嚼錠清除菸圈與煙霧區由 ClearableSmoke（A13）負責。
/// 掛在 BOSS 根物件，讀同一個物件上 BossController 的狀態決定要不要攻擊；遊戲暫停、「暫停計時」中不攻擊。
/// 規格見 docs/INTERFACES.md 第 14 節。
/// 【A14 完成】地面菸圈；【A16-1 完成】天上菸圈與煙霧區；【A16-2 完成】物理攻擊。
/// 12/03：揮拳預備改 1.5 秒；加簡易揮拳動畫（球當拳頭，暫時外觀）。
/// </summary>
public class BossAttack : MonoBehaviour
{
    [Header("引用")]
    [Tooltip("菸圈 Prefab（Prefabs/Boss/SmokeRing.prefab）")]
    [SerializeField] private BossSmokeRing _smokeRingPrefab;

    [Tooltip("菸圈的發射點。留空用 BOSS 根物件往上 2 公尺")]
    [SerializeField] private Transform _ringMuzzle;

    [Tooltip("瞄準玩家腳底往上幾公尺（胸口）")]
    [SerializeField] private float _aimHeight = 1f;

    [Tooltip("哪些 Layer 會擋住菸圈（牆、地面）。預設全部；Trigger 碰撞體不會擋")]
    [SerializeField] private LayerMask _ringObstacleMask = ~0;

    [Header("小菸圈（地面、天上共用同一組）")]
    [Tooltip("地面：每隔幾秒吐一個")]
    [SerializeField] private float _smokeRingInterval = 2.6f;
    [Tooltip("（A28）天上：每隔幾秒吐一個【暫定】。比地面慢，因為 BOSS 平常面向飛行方向、發射前才轉向玩家")]
    [SerializeField] private float _skyRingInterval = 4f;
    [Tooltip("命中玩家扣多少 HP")]
    [SerializeField] private float _smokeRingDamage = 6f;
    [Tooltip("飛行速度（公尺／秒）【暫定】")]
    [SerializeField] private float _smokeRingSpeed = 6f;
    [Tooltip("存在幾秒後消失（地面、天上共用）【暫定】")]
    [SerializeField] private float _smokeRingLifetime = 10f;
    [Tooltip("命中判定半徑（公尺）【暫定】")]
    [SerializeField] private float _smokeRingHitRadius = 0.8f;

    [Header("煙霧區（天上的菸圈沒打中、落到地面時留下）")]
    [Tooltip("煙霧區 Prefab（Prefabs/Boss/SmokeZone.prefab）。留空 = 不留煙霧區")]
    [SerializeField] private BossSmokeZone _smokeZonePrefab;
    [Tooltip("煙霧區存在幾秒")]
    [SerializeField] private float _smokeZoneDuration = 20f;
    [Tooltip("煙霧區半徑（公尺）【暫定】")]
    [SerializeField] private float _smokeZoneRadius = 3f;

    [Header("物理攻擊（菸全部捏熄後）")]
    [Tooltip("玩家在幾公尺內會被攻擊")]
    [SerializeField] private float _meleeRange = 3f;
    [Tooltip("每隔幾秒揮擊一次")]
    [SerializeField] private float _meleeInterval = 3f;
    [Tooltip("命中扣多少 HP")]
    [SerializeField] private float _meleeDamage = 10f;
    [Tooltip("揮下前的預備時間（秒），讓玩家有機會閃開（12/03 A 決定 0.6 → 1.5）")]
    [SerializeField] private float _meleeWindup = 1.5f;

    [Header("簡易揮拳動畫（暫時外觀，B 做好正式動畫後可取消勾選）")]
    [Tooltip("勾選 = 最終局面時在 BOSS 身前顯示一顆球當拳頭：預備時往後拉、揮下時往前打")]
    // 2026-12-17：BOSS 正式外觀已有手臂揮拳動畫（B 的 BossVisualAnimator），暫時的球拿掉（改名讓場景舊的勾選失效）
    [SerializeField] private bool _showSimpleFistV2 = false;
    [Tooltip("拳頭球的直徑（公尺）")]
    [SerializeField] private float _fistSize = 0.8f;
    [Tooltip("拳頭離地高度（公尺）")]
    [SerializeField] private float _fistHeight = 1.6f;
    [Tooltip("平常拳頭在 BOSS 中心前方幾公尺")]
    [SerializeField] private float _fistRestDistance = 1.3f;
    [Tooltip("揮下時拳頭打到 BOSS 中心前方幾公尺")]
    [SerializeField] private float _fistPunchDistance = 2.8f;

    private const float DefaultMuzzleHeight = 2f;

    private BossController _controller;
    private PlayerHealth _player;
    private BossState _lastState = BossState.Inactive;
    private float _ringCooldown;
    private bool _warnedMissingPrefab;
    private bool _warnedMissingZonePrefab;
    private bool _isWindingUp;
    private float _windupRemaining;
    private float _meleeCooldown;
    private readonly List<BossSmokeRing> _activeRings = new List<BossSmokeRing>();
    private readonly List<BossSmokeZone> _activeZones = new List<BossSmokeZone>();

    // 簡易揮拳動畫
    private Transform _fist;
    private Renderer _fistRenderer;
    private float _punchTimer;      // 揮下後的出拳動畫剩餘秒數
    private bool _lastSwingHit;
    private const float PunchAnimSeconds = 0.35f;
    private static readonly Color FistIdleColor = new Color(0.55f, 0.5f, 0.45f);
    private static readonly Color FistWindupColor = new Color(1f, 0.55f, 0.1f);
    private static readonly Color FistHitColor = new Color(1f, 0.15f, 0.1f);

    /// <summary>場上還在飛的菸圈數量（開發者工具用）。</summary>
    public int ActiveRingCount => _activeRings.Count;

    /// <summary>場上的煙霧區數量（開發者工具用）。</summary>
    public int ActiveZoneCount => _activeZones.Count;

    /// <summary>距離下一個菸圈還有幾秒（開發者工具用；不在吐菸圈的狀態時是下次開始吐時的完整間隔）。</summary>
    public float SmokeRingCooldownRemaining => Mathf.Max(0f, _ringCooldown);

    /// <summary>吐出小菸圈時觸發。參數：起點、方向（已正規化）。B 播特效、音效。</summary>
    public event Action<Vector3, Vector3> OnSmokeRingFired;

    /// <summary>
    /// 天上的菸圈落地、留下煙霧區時觸發。參數：位置、半徑、存在秒數。B 播落地特效、音效
    /// （煙霧區本身的外觀放在 SmokeZoneVisual.prefab，不用另外生成）。
    /// </summary>
    public event Action<Vector3, float, float> OnSmokeZoneSpawned;

    /// <summary>物理攻擊的預備動作開始時觸發（Final，玩家在範圍內）。B 播舉手動畫，_meleeWindup 秒後揮下。</summary>
    public event Action OnMeleeWindup;

    /// <summary>物理攻擊揮下時觸發。參數：有沒有打中玩家（揮下那一刻玩家還在範圍內才算打中）。</summary>
    public event Action<bool> OnMeleeSwing;

    /// <summary>是否正在物理攻擊的預備動作中（開發者工具用）。</summary>
    public bool IsMeleeWindingUp => _isWindingUp;

    /// <summary>距離下一次可以物理攻擊還有幾秒（開發者工具用；預備中是揮下前的剩餘秒數）。</summary>
    public float MeleeCooldownRemaining => Mathf.Max(0f, _isWindingUp ? _windupRemaining : _meleeCooldown);

    /// <summary>物理攻擊距離（公尺，水平距離）。</summary>
    public float MeleeRange => _meleeRange;

    private void Awake()
    {
        _controller = GetComponent<BossController>();
        if (_controller == null)
        {
            Debug.LogWarning("[BossAttack] 同一個物件上找不到 BossController，BOSS 不會攻擊。", this);
        }
        _ringCooldown = _smokeRingInterval;
    }

    private void Update()
    {
        if (_controller == null)
        {
            return;
        }

        BossState state = _controller.State;
        if (state != _lastState)
        {
            // 剛進入會吐菸圈的狀態：重新計時（第一個菸圈在一個間隔之後）
            _lastState = state;
            _ringCooldown = GetRingInterval(state);
            _isWindingUp = false;
            _windupRemaining = 0f;
            _meleeCooldown = 0f; // 進入 Final 降落完成後，玩家一靠近就開始第一次預備動作
        }

        if (!CanAct())
        {
            return;
        }

        // 地面、天上都吐菸圈；天上吐的落到地面會留下煙霧區。Final 不吐菸圈，改物理攻擊
        if (state == BossState.Ground || state == BossState.Sky)
        {
            _ringCooldown -= Time.deltaTime;
            if (_ringCooldown <= 0f)
            {
                _ringCooldown += GetRingInterval(state);
                FireSmokeRing(state == BossState.Sky);
            }
        }
        else if (state == BossState.Final)
        {
            UpdateMelee(Time.deltaTime);
        }
    }

    private void LateUpdate()
    {
        UpdateSimpleFist();
    }

    /// <summary>簡易揮拳動畫：只在最終局面顯示。預備時拳頭慢慢往後拉（變橘色），揮下時快速打出去（打中變紅色）。</summary>
    private void UpdateSimpleFist()
    {
        bool show = _showSimpleFistV2 && _controller != null && _controller.State == BossState.Final;
        if (!show)
        {
            if (_fist != null && _fist.gameObject.activeSelf)
            {
                _fist.gameObject.SetActive(false);
            }
            return;
        }

        if (_fist == null)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "SimpleFist（暫時外觀）";
            Destroy(sphere.GetComponent<Collider>());
            _fist = sphere.transform;
            _fist.SetParent(transform, true);
            _fistRenderer = sphere.GetComponent<Renderer>();
        }
        if (!_fist.gameObject.activeSelf)
        {
            _fist.gameObject.SetActive(true);
        }

        // 拳頭朝向玩家（沒有玩家時朝 BOSS 前方）
        Vector3 dir = transform.forward;
        if (_player == null)
        {
            _player = FindFirstObjectByType<PlayerHealth>();
        }
        if (_player != null)
        {
            Vector3 toPlayer = _player.transform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude > 0.01f)
            {
                dir = toPlayer.normalized;
            }
        }
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = Vector3.forward;
        }
        dir.Normalize();

        float distance = _fistRestDistance;
        float extraHeight = 0f;
        Color color = FistIdleColor;
        if (_isWindingUp)
        {
            // 預備：往後拉、舉高，越接近揮下越明顯
            float t = _meleeWindup > 0f ? 1f - Mathf.Clamp01(_windupRemaining / _meleeWindup) : 1f;
            distance = Mathf.Lerp(_fistRestDistance, _fistRestDistance * 0.4f, t);
            extraHeight = Mathf.Lerp(0f, 1.2f, t);
            color = Color.Lerp(FistIdleColor, FistWindupColor, t);
            _fist.localScale = Vector3.one * (_fistSize * (1f + 0.15f * Mathf.Sin(Time.time * 20f) * t));
        }
        else if (_punchTimer > 0f)
        {
            // 揮下：快速打出去再收回
            _punchTimer -= Time.deltaTime;
            float p = 1f - Mathf.Clamp01(_punchTimer / PunchAnimSeconds);
            float reach = Mathf.Sin(p * Mathf.PI); // 0 → 1 → 0
            distance = Mathf.Lerp(_fistRestDistance, _fistPunchDistance, reach);
            extraHeight = Mathf.Lerp(0.6f, -0.3f, p);
            color = _lastSwingHit ? FistHitColor : FistWindupColor;
            _fist.localScale = Vector3.one * _fistSize * 1.2f;
        }
        else
        {
            // 平常：輕輕上下晃
            extraHeight = Mathf.Sin(Time.time * 3f) * 0.1f;
            _fist.localScale = Vector3.one * _fistSize;
        }

        _fist.position = transform.position + dir * distance + Vector3.up * (_fistHeight + extraHeight);
        if (_fistRenderer != null)
        {
            _fistRenderer.material.color = color;
        }
    }

    /// <summary>
    /// 最終局面的物理攻擊：降落完成後，冷卻好了而且玩家在 _meleeRange 公尺內（水平距離）→ 預備 _meleeWindup 秒（OnMeleeWindup）
    /// → 揮下（OnMeleeSwing）：那一刻玩家還在範圍內才扣 _meleeDamage HP。從這次揮下到下次揮下最快 _meleeInterval 秒。
    /// </summary>
    private void UpdateMelee(float deltaTime)
    {
        if (_controller.IsMovingVertically || _controller.IsReturningHome)
        {
            return; // 還在飛回原點（A28）或降落
        }

        if (_isWindingUp)
        {
            _windupRemaining -= deltaTime;
            if (_windupRemaining > 0f)
            {
                return;
            }

            _isWindingUp = false;
            _windupRemaining = 0f;
            _meleeCooldown = Mathf.Max(0f, _meleeInterval - _meleeWindup);

            bool hit = IsPlayerInMeleeRange();
            if (hit)
            {
                _player.TakeDamage(_meleeDamage, DamageSource.BossMelee);
            }
            Debug.Log("[BossAttack] 物理攻擊揮下：" + (hit ? "打中玩家（" + _meleeDamage + "）" : "沒打中"), this);
            _punchTimer = PunchAnimSeconds;
            _lastSwingHit = hit;
            OnMeleeSwing?.Invoke(hit);
            return;
        }

        if (_meleeCooldown > 0f)
        {
            _meleeCooldown -= deltaTime;
            return;
        }

        if (IsPlayerInMeleeRange())
        {
            _isWindingUp = true;
            _windupRemaining = _meleeWindup;
            Debug.Log("[BossAttack] 物理攻擊預備（" + _meleeWindup + " 秒後揮下）", this);
            OnMeleeWindup?.Invoke();
        }
    }

    /// <summary>玩家離 BOSS 中心的水平距離在 _meleeRange 內。</summary>
    private bool IsPlayerInMeleeRange()
    {
        if (_player == null)
        {
            _player = FindFirstObjectByType<PlayerHealth>();
            if (_player == null)
            {
                return false;
            }
        }
        Vector3 offset = _player.transform.position - transform.position;
        offset.y = 0f;
        return offset.magnitude <= _meleeRange;
    }

    /// <summary>
    /// 【只給 BossController】BOSS 被打倒時：移除場上所有菸圈與煙霧區（不觸發口嚼錠的清除特效）。之後狀態不是地面、天上就不會再吐。
    /// </summary>
    public void StopAndClearAll()
    {
        BossSmokeZone[] zones = _activeZones.ToArray();
        _activeZones.Clear();
        foreach (BossSmokeZone zone in zones)
        {
            if (zone != null)
            {
                zone.Despawn();
            }
        }

        // 先複製一份：Despawn 會透過 OnDestroy 把自己從清單移除
        BossSmokeRing[] rings = _activeRings.ToArray();
        _activeRings.Clear();
        foreach (BossSmokeRing ring in rings)
        {
            if (ring != null)
            {
                ring.Despawn();
            }
        }
        _ringCooldown = _smokeRingInterval;
    }

    /// <summary>
    /// 清掉範圍內的煙霧區，回傳清掉幾個。A13 起等於呼叫 ClearableSmoke.ClearInRadius
    /// （PlayerEffects 的口嚼錠直接呼叫 ClearableSmoke；清除特效請聽 ClearableSmoke.OnCleared）。
    /// 只有煙霧區（BossSmokeZone）登記在 ClearableSmoke；A14 決定菸圈不登記，口嚼錠不清菸圈。
    /// </summary>
    public int ClearSmokeInRadius(Vector3 center, float radius)
    {
        return ClearableSmoke.ClearInRadius(center, radius);
    }

    /// <summary>（A28）目前狀態的菸圈間隔：天上 _skyRingInterval，其他 _smokeRingInterval。</summary>
    private float GetRingInterval(BossState state)
    {
        return state == BossState.Sky ? _skyRingInterval : _smokeRingInterval;
    }

    private void FireSmokeRing(bool fromSky)
    {
        if (_smokeRingPrefab == null)
        {
            if (!_warnedMissingPrefab)
            {
                _warnedMissingPrefab = true;
                Debug.LogWarning("[BossAttack] 沒有指定菸圈 Prefab，請執行選單 Tools/Smokee/A - A14 建立 BOSS Prefab。", this);
            }
            return;
        }

        if (_player == null)
        {
            _player = FindFirstObjectByType<PlayerHealth>();
            if (_player == null)
            {
                return;
            }
        }

        Vector3 origin = _ringMuzzle != null ? _ringMuzzle.position : transform.position + Vector3.up * DefaultMuzzleHeight;
        Vector3 target = _player.transform.position + Vector3.up * _aimHeight;
        Vector3 direction = target - origin;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = transform.forward;
        }
        direction.Normalize();

        BossSmokeRing ring = Instantiate(_smokeRingPrefab, origin, Quaternion.LookRotation(direction));
        _activeRings.Add(ring);
        ring.Launch(direction, _smokeRingSpeed, _smokeRingDamage, _smokeRingLifetime, _smokeRingHitRadius,
                    transform, _ringObstacleMask, fromSky ? (Action<Vector3>)SpawnSmokeZone : null, HandleRingEnded);

        OnSmokeRingFired?.Invoke(origin, direction);
    }

    private void HandleRingEnded(BossSmokeRing ring)
    {
        _activeRings.Remove(ring);
    }

    /// <summary>天上的菸圈落到地面：在落點生成煙霧區。BOSS 已被打倒時不生成。</summary>
    private void SpawnSmokeZone(Vector3 position)
    {
        if (this == null || _controller == null || _controller.State == BossState.Defeated)
        {
            return;
        }
        if (_smokeZonePrefab == null)
        {
            if (!_warnedMissingZonePrefab)
            {
                _warnedMissingZonePrefab = true;
                Debug.LogWarning("[BossAttack] 沒有指定煙霧區 Prefab，天上的菸圈落地不會留下煙霧區。請執行選單 Tools/Smokee/A - A16 建立煙霧區 Prefab。", this);
            }
            return;
        }

        BossSmokeZone zone = Instantiate(_smokeZonePrefab, position, Quaternion.identity);
        _activeZones.Add(zone);
        float zoneSeconds = _smokeZoneDuration < 10f ? 20f : _smokeZoneDuration;
        zone.Initialize(zoneSeconds, _smokeZoneRadius, HandleZoneEnded);
        Debug.Log("[BossAttack] 菸圈落地，留下煙霧區（半徑 " + _smokeZoneRadius + "、" + zoneSeconds + " 秒）。", this);

        OnSmokeZoneSpawned?.Invoke(position, _smokeZoneRadius, zoneSeconds);
    }

    private void HandleZoneEnded(BossSmokeZone zone)
    {
        _activeZones.Remove(zone);
    }

    /// <summary>遊戲 Playing、而且沒有「暫停計時」時才攻擊；沒有 GameManager 時一律可以（方便單獨測試）。</summary>
    private static bool CanAct()
    {
        GameManager gameManager = GameManager.Instance;
        return gameManager == null || (gameManager.State == GameState.Playing && !gameManager.IsTimerPaused);
    }

    private void OnValidate()
    {
        _aimHeight = Mathf.Max(0f, _aimHeight);
        _smokeRingInterval = Mathf.Max(0.1f, _smokeRingInterval);
        _skyRingInterval = Mathf.Max(0.1f, _skyRingInterval);
        _smokeRingDamage = Mathf.Max(0f, _smokeRingDamage);
        _smokeRingSpeed = Mathf.Max(0f, _smokeRingSpeed);
        _smokeRingLifetime = Mathf.Max(0.1f, _smokeRingLifetime);
        _smokeRingHitRadius = Mathf.Max(0f, _smokeRingHitRadius);
        _smokeZoneDuration = Mathf.Max(0.1f, _smokeZoneDuration);
        _smokeZoneRadius = Mathf.Max(0f, _smokeZoneRadius);
        _meleeRange = Mathf.Max(0f, _meleeRange);
        _meleeInterval = Mathf.Max(0.1f, _meleeInterval);
        _meleeDamage = Mathf.Max(0f, _meleeDamage);
        _meleeWindup = Mathf.Max(0f, _meleeWindup);
        _fistSize = Mathf.Max(0.05f, _fistSize);
    }
}
