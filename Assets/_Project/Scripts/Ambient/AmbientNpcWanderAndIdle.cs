using UnityEngine;

/// <summary>
/// B26 街道環境 NPC 動作與防穿模控制器：
/// - 自動補上 CapsuleCollider 與 Rigidbody（鎖定旋轉防傾倒、不穿牆、不與玩家及其他 NPC 穿模）。
/// - 若模型有骨架 Animator（如 Hodaart 角色），直接驅動內建關節動畫（Walking / Idle / Greeting）並關閉 Root Motion。
/// - 提示型 NPC（canWander = false）：站原地自然待機（Idle），玩家走近時平滑轉身面向玩家並揮手打招呼（Greeting）。
/// - 其他路人／吸菸／戒菸 NPC（canWander = true）：在站點半徑 2.5 公尺內悠閒散步（Walking）與停下休息（Idle），
///   前方遇障礙（牆、車、長椅、玩家、其他 NPC）自動停步換方向，劇情與暫停期間立即停住待機。
/// </summary>
public class AmbientNpcWanderAndIdle : MonoBehaviour
{
    [Header("移動設定")]
    public bool canWander = true;
    public float wanderRadius = 2.5f;
    public float walkSpeed = 1.05f;
    public float pauseMin = 1.8f;
    public float pauseMax = 4.2f;
    public float lookAtPlayerDistance = 5.5f;
    public float greetingCooldown = 10f;

    private static readonly int WalkingHash = Animator.StringToHash("Walking");
    private static readonly int GreetingHash = Animator.StringToHash("Greeting");

    private Vector3 _homePos;
    private Quaternion _homeRot;
    private Vector3 _baseScale;
    private Vector3 _targetPos;
    private bool _isWalking;
    private float _stateTimer;
    private float _seed;
    private Transform _player;

    private Animator _animator;
    private Rigidbody _rb;
    private bool _hasWalkingBool;
    private bool _hasGreetingTrigger;
    private bool _playerWasNear;
    private float _nextGreetingTime;

    private void Awake()
    {
        EnsureSolidPhysics();

        _homePos = transform.position;
        _homeRot = transform.rotation;
        _baseScale = transform.localScale;
        _seed = Random.Range(0f, 100f);
        _stateTimer = Random.Range(0.5f, pauseMax);
        walkSpeed = Random.Range(0.95f, 1.3f);

        CacheAnimator();
    }

    /// <summary>確保 NPC 身上有實體膠囊碰撞體與防傾倒剛體，避免與玩家、物件或其他路人穿模。</summary>
    public void EnsureSolidPhysics()
    {
        CapsuleCollider col = GetComponent<CapsuleCollider>();
        if (col == null)
        {
            col = gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.34f;
            col.height = 1.72f;
            col.center = new Vector3(0f, 0.86f, 0f);
            col.isTrigger = false;
        }

        _rb = GetComponent<Rigidbody>();
        if (_rb == null)
        {
            _rb = gameObject.AddComponent<Rigidbody>();
        }
        _rb.mass = 80f;
        _rb.linearDamping = 10f;
        _rb.angularDamping = 10f;
        _rb.useGravity = false;
        _rb.isKinematic = false;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        _rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
    }

    private void CacheAnimator()
    {
        _animator = GetComponentInChildren<Animator>();
        if (_animator == null) return;

        // 位置與轉向由本腳本控制，避免動畫 Root Motion 把角色拖離人行道
        _animator.applyRootMotion = false;

        if (_animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in _animator.parameters)
        {
            if (p.nameHash == WalkingHash && p.type == AnimatorControllerParameterType.Bool)
                _hasWalkingBool = true;
            else if (p.nameHash == GreetingHash && p.type == AnimatorControllerParameterType.Trigger)
                _hasGreetingTrigger = true;
        }
    }

    private void SetWalkingAnim(bool walking)
    {
        if (_animator != null && _hasWalkingBool && _animator.isActiveAndEnabled)
        {
            _animator.SetBool(WalkingHash, walking);
        }
    }

    private void TriggerGreetingAnim()
    {
        if (_animator != null && _hasGreetingTrigger && _animator.isActiveAndEnabled)
        {
            _animator.SetTrigger(GreetingHash);
        }
    }

    private void FixedUpdate()
    {
        // 避免被擦撞後持續滑動
        if (_rb != null && !_rb.isKinematic)
        {
            _rb.linearVelocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
        }
    }

    private void Update()
    {
        // 劇情、對話、小互動、暫停期間靜止並切回 Idle
        GameManager gm = GameManager.Instance;
        if (gm != null && (gm.State != GameState.Playing || gm.IsInterrupted))
        {
            SetWalkingAnim(false);
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;

        if (_player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
        }

        float t = Time.time + _seed;

        if (!canWander)
        {
            SetWalkingAnim(false);
            UpdateStationaryIdle(t, dt, allowGreeting: true);
            return;
        }

        if (_isWalking)
        {
            UpdateWalking(dt);
        }
        else
        {
            SetWalkingAnim(false);
            UpdateStationaryIdle(t, dt, allowGreeting: false);
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                PickNextTarget();
            }
        }
    }

    private void UpdateStationaryIdle(float t, float dt, bool allowGreeting)
    {
        if (_animator == null)
        {
            float breath = Mathf.Sin(t * 2.3f) * 0.02f;
            transform.localScale = new Vector3(_baseScale.x * (1f - breath * 0.25f), _baseScale.y * (1f + breath), _baseScale.z * (1f - breath * 0.25f));
        }

        bool playerNear = false;
        if (_player != null)
        {
            Vector3 toPlayer = _player.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (dist > 0.2f && dist <= lookAtPlayerDistance)
            {
                playerNear = true;
                Quaternion lookRot = Quaternion.LookRotation(toPlayer.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, dt * 4f);

                if (allowGreeting && !_playerWasNear && Time.time >= _nextGreetingTime)
                {
                    TriggerGreetingAnim();
                    _nextGreetingTime = Time.time + greetingCooldown;
                }
            }
        }

        _playerWasNear = playerNear;

        if (!playerNear)
        {
            float glanceYaw = Mathf.Sin(t * 0.55f) * 18f;
            Quaternion idleRot = _homeRot * Quaternion.Euler(0f, glanceYaw, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, idleRot, dt * 1.6f);
        }
    }

    private void PickNextTarget()
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            Vector2 rnd = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = _homePos + new Vector3(rnd.x, 0f, rnd.y);
            Vector3 dir = candidate - transform.position;
            dir.y = 0f;
            if (dir.magnitude < 0.75f) continue;

            if (!IsPathBlocked(dir.normalized, dir.magnitude + 0.35f))
            {
                _targetPos = candidate;
                _isWalking = true;
                _stateTimer = 5.5f;
                SetWalkingAnim(true);
                return;
            }
        }
        _stateTimer = Random.Range(pauseMin, pauseMax);
    }

    private bool IsPathBlocked(Vector3 dir, float distance)
    {
        Vector3 origin = transform.position + Vector3.up * 0.85f;
        RaycastHit[] hits = Physics.SphereCastAll(origin, 0.36f, dir, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            Transform ht = hits[i].transform;
            if (ht == transform || ht.IsChildOf(transform)) continue;
            if (hits[i].normal.y > 0.7f) continue; // 地面或緩坡不算阻擋
            return true;
        }
        return false;
    }

    private void UpdateWalking(float dt)
    {
        _stateTimer -= dt;
        Vector3 to = _targetPos - transform.position;
        to.y = 0f;
        float dist = to.magnitude;

        if (dist <= 0.2f || _stateTimer <= 0f)
        {
            _isWalking = false;
            _homeRot = transform.rotation;
            _stateTimer = Random.Range(pauseMin, pauseMax);
            SetWalkingAnim(false);
            return;
        }

        Vector3 dir = to.normalized;
        // 前方臨時遇障礙（牆、車、長椅、玩家或其他路人）就立刻停下防穿模
        if (IsPathBlocked(dir, 0.9f))
        {
            _isWalking = false;
            _stateTimer = Random.Range(pauseMin, pauseMax);
            SetWalkingAnim(false);
            return;
        }

        Vector3 nextPos = transform.position + dir * Mathf.Min(walkSpeed * dt, dist);
        if (Physics.Raycast(nextPos + Vector3.up * 1.5f, Vector3.down, out RaycastHit ground, 4f, ~0, QueryTriggerInteraction.Ignore)
            && !ground.transform.IsChildOf(transform))
        {
            nextPos.y = ground.point.y;
        }

        if (_rb != null)
            _rb.MovePosition(nextPos);
        else
            transform.position = nextPos;

        Quaternion moveRot = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, moveRot, dt * 6.5f);
        SetWalkingAnim(true);
    }
}
