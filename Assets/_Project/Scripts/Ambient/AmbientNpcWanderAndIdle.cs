using UnityEngine;

/// <summary>
/// B26 街道環境 NPC 動作與防穿模控制器：
/// - 自動補上 CapsuleCollider 與 Rigidbody（鎖定旋轉防傾倒、不穿牆、不與玩家及其他 NPC 穿模）。
/// - 若模型有骨架 Animator（如 Hodaart 角色），直接驅動內建關節動畫（Walking / Idle / Greeting）並關閉 Root Motion。
/// - 提示型 NPC（canWander = false）：站原地自然待機（Idle），玩家走近時平滑轉身面向玩家並揮手打招呼（Greeting）。
/// - 其他路人／吸菸／戒菸 NPC（canWander = true）：在站點半徑 2.5 公尺內悠閒散步（Walking）與停下休息（Idle），
///   前方遇障礙（牆、車、長椅、玩家、其他 NPC）自動停步換方向，劇情與暫停期間立即停住待機。
/// 【A 經使用者授權修改 B 的檔案，2026-12-16】
/// - 開場（GameState.Opening，含「接受」路線）也照常走動；只有暫停、結算、中斷（對話、過場）時停下。
/// - Rigidbody 改成 Kinematic、關掉插值，位置與方向直接由本腳本設定（原本插值會把方向蓋回去，造成「身體朝前、人往旁邊滑」或原地踏步）。
/// - roamWholeStreet：和 A 的 AmbientPedestrians 路人一樣，在整個路人走動範圍內隨意走動（找不到範圍時照舊在站點附近散步）。
/// </summary>
public class AmbientNpcWanderAndIdle : MonoBehaviour
{
    [Header("移動設定")]
    public bool canWander = true;
    [Tooltip("（A 代改）勾選 = 和路人一樣在整個路人走動範圍（AmbientPedestrians 的範圍）內隨意走動；不勾 = 在站點半徑內散步")]
    public bool roamWholeStreet = false;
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
    private AmbientPedestrians _pedestrians; // A 代改：整條街走動時借用路人的走動範圍

    private Animator _animator;
    private Rigidbody _rb;
    private bool _hasWalkingBool;
    private bool _hasGreetingTrigger;
    private bool _playerWasNear;
    private float _nextGreetingTime;

    private void Awake()
    {
        EnsureSolidPhysics();

        // 【A 修改 B 的檔案，2026-12-17】出生點如果放在籬笆、樹叢、長椅上，先貼回下方真正的地面
        SnapToLowestGround();
        BalanceHeight(); // 【A 新增，2026-12-17】太高、太矮的路人等比例縮放到合理身高
        _homePos = transform.position;
        _homeRot = transform.rotation;
        _baseScale = transform.localScale;
        _seed = Random.Range(0f, 100f);
        _stateTimer = Random.Range(0.5f, pauseMax);
        walkSpeed = Random.Range(0.95f, 1.3f);

        CacheAnimator();
    }

    /// <summary>【A 新增，2026-12-17】量模型高度，太突兀時等比例縮放（和 AmbientPedestrians 同一套標準）。</summary>
    private void BalanceHeight()
    {
        float bottom = float.MaxValue, top = float.MinValue;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r.name.Contains("Bubble") || r.name.Contains("Marker")) continue;
            bottom = Mathf.Min(bottom, r.bounds.min.y);
            top = Mathf.Max(top, r.bounds.max.y);
        }
        if (top <= bottom) return;
        float factor = AmbientPedestrians.PedestrianHeightFactor(top - Mathf.Min(bottom, transform.position.y));
        if (Mathf.Abs(factor - 1f) > 0.01f) transform.localScale *= factor;
    }

    /// <summary>【A 新增，2026-12-17】從腳底往下找最低的平面（2.5 公尺內），把 NPC 放到上面。</summary>
    private void SnapToLowestGround()
    {
        Vector3 from = transform.position + Vector3.up * 0.5f;
        float lowest = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.normal.y < 0.7f) continue;
            if (hit.point.y < lowest) lowest = hit.point.y;
        }
        if (lowest < float.MaxValue)
        {
            Vector3 p = transform.position;
            p.y = lowest;
            transform.position = p;
        }
    }

    /// <summary>【A 新增，2026-12-17】往下找和 referenceY 最接近、而且差距在 tolerance 內的平面。</summary>
    private bool TryFindGroundNear(Vector3 at, float referenceY, float tolerance, out float groundY)
    {
        groundY = referenceY;
        float best = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 1.5f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(transform) || hit.normal.y < 0.7f) continue;
            float diff = Mathf.Abs(hit.point.y - referenceY);
            if (diff < tolerance && diff < best)
            {
                best = diff;
                groundY = hit.point.y;
            }
        }
        return best < float.MaxValue;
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
        // A 代改（12/16）：Kinematic＋不插值。不會被玩家推走，玩家仍然撞得到；位置、方向由本腳本直接設定，不會被物理蓋回去
        _rb.isKinematic = true;
        _rb.interpolation = RigidbodyInterpolation.None;
        _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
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
        // A 代改（12/16）：開場（Opening）整段照常走動（序章的 "Prologue" 中斷會一直持續到開場演出結束，所以開場不看中斷）；
        // 遊戲中只有暫停、結算、中斷（對話、小互動、過場）時停下
        GameManager gm = GameManager.Instance;
        if (gm != null && (gm.State == GameState.Paused || gm.State == GameState.Ended
                           || (gm.State == GameState.Playing && gm.IsInterrupted)))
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
        // A 代改（12/16）：在整個路人走動範圍內挑目的地；只檢查前方一小段有沒有擋住，走路途中被擋住再停下換方向
        if (roamWholeStreet)
        {
            if (_pedestrians == null) _pedestrians = FindFirstObjectByType<AmbientPedestrians>(FindObjectsInactive.Include);
            if (_pedestrians != null)
            {
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    if (!_pedestrians.TryGetRandomWalkPoint(out Vector3 point)) break;
                    Vector3 dir = point - transform.position;
                    dir.y = 0f;
                    if (dir.magnitude < 1.5f) continue;
                    if (StoryLocationController.IsInsideAnyStoryArea(point, 2.0f)) continue;
                    if (IsPathBlocked(dir.normalized, 1.2f)) continue;
                    _targetPos = point;
                    _isWalking = true;
                    _stateTimer = dir.magnitude / Mathf.Max(0.1f, walkSpeed) + 3f;
                    SetWalkingAnim(true);
                    return;
                }
                _stateTimer = Random.Range(pauseMin, pauseMax);
                return;
            }
        }

        for (int attempt = 0; attempt < 6; attempt++)
        {
            Vector2 rnd = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = _homePos + new Vector3(rnd.x, 0f, rnd.y);
            Vector3 dir = candidate - transform.position;
            dir.y = 0f;
            if (dir.magnitude < 0.75f) continue;
            if (StoryLocationController.IsInsideAnyStoryArea(candidate, 2.0f)) continue;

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
            if (ht.GetComponentInParent<SmokeMonster>() != null) continue; // A 代改：跟著吸菸者繞圈的菸怪不算阻擋，否則吸菸者幾乎走不動
            return true;
        }

        // 個人防穿模與間距檢查：其他 NPC 維持 2.5 公尺安全間距避免擠成一團，玩家維持 0.9 公尺防穿模
        Collider[] nearby = Physics.OverlapSphere(origin + dir * 1.15f, 1.45f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < nearby.Length; i++)
        {
            Transform nt = nearby[i].transform;
            if (nt == transform || nt.IsChildOf(transform)) continue;

            bool isPlayer = nt.GetComponentInParent<PlayerController>() != null;
            bool isOtherNpc = nt.GetComponentInParent<AmbientNpcWanderAndIdle>() != null
                || nt.GetComponentInParent<SmokerWalkToRoomAgent>() != null
                || nt.GetComponentInParent<SmokerNPC>() != null
                || (nt.parent != null && nt.parent.GetComponent<AmbientPedestrians>() != null);

            if (!isPlayer && !isOtherNpc) continue;

            Vector3 toOther = nt.position - transform.position;
            toOther.y = 0f;
            float limit = isPlayer ? 0.95f : 2.5f;
            if (toOther.magnitude < limit && Vector3.Dot(toOther.normalized, dir) > -0.1f)
            {
                return true;
            }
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
        // 任何小故事場景（無論是否進行中）都禁止一般／隨機 NPC 進入
        bool enteringStory = StoryLocationController.IsInsideAnyStoryArea(transform.position + dir * 0.7f, 1.8f)
            && !StoryLocationController.IsInsideAnyStoryArea(transform.position, 1.8f);
        if (enteringStory || IsPathBlocked(dir, 0.9f))
        {
            _isWalking = false;
            _stateTimer = Random.Range(pauseMin, pauseMax);
            SetWalkingAnim(false);
            return;
        }

        Vector3 nextPos = transform.position + dir * Mathf.Min(walkSpeed * dt, dist);
        // 【A 修改，2026-12-17】只找和「站點地面高度」差不到 0.35 公尺的地面，不會一步步爬上籬笆、樹叢
        if (TryFindGroundNear(nextPos, _homePos.y, 0.35f, out float groundY))
        {
            nextPos.y = groundY;
        }

        // A 代改（12/16）：Kinematic，直接設定位置（原本在 Update 呼叫 MovePosition，和物理更新頻率不同步）
        transform.position = nextPos;

        Quaternion moveRot = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, moveRot, dt * 6.5f);
        SetWalkingAnim(true);
    }
}
