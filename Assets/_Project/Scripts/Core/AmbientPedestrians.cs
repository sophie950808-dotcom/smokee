using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 街上隨機走動的路人（12/03 新增，純裝飾）：第一、二階段在 _area 範圍內生成幾個膠囊路人，
/// 隨機找點走過去、被擋住就換目的地；其他階段（開場、教學、第三階段、結局）藏起來。
/// 路人不能被攻擊、不影響淨化進度，也不保存任何遊戲狀態。只聽 PhaseManager.OnPhaseChanged。
/// P10（12/15）：_visualPrefabs 有放路人外觀 Prefab 時改用路人模型（原點在腳底、加看不見的膠囊碰撞體、走路時開 Animator 的 Walking）；
/// 沒放就和以前一樣用膠囊。B25 的 AmbientDialogueManager 會把環境對話掛在這裡產生的路人上。
/// _area 是一個空物件：用移動／縮放／旋轉工具調整，範圍 = 它的縮放大小（Scene 視窗會畫青色框）。
/// </summary>
public class AmbientPedestrians : MonoBehaviour
{
    [Header("範圍")]
    [Tooltip("路人走動的長方形範圍（空物件，縮放 = 範圍大小）。物件的高度請放在地面")]
    [SerializeField] private Transform _area;

    [Header("路人")]
    [Tooltip("路人數量")]
    [SerializeField] private int _count = 5;
    [Tooltip("走路速度範圍（公尺／秒）")]
    [SerializeField] private Vector2 _speedRange = new Vector2(1.0f, 1.6f);
    [Tooltip("走到目的地後停幾秒（隨機範圍）")]
    [SerializeField] private Vector2 _pauseRange = new Vector2(0.5f, 3f);
    [Tooltip("路人身高（公尺）")]
    [SerializeField] private float _height = 1.7f;
    [Header("外觀（P10）")]
    [Tooltip("路人外觀 Prefab（Prefabs/Characters/Passersby/CharacterVisual_PasserbyNN）。有放就依序使用（第 1 個路人用第 1 個…），數量建議和路人數量相同；沒放就用下面的膠囊")]
    [SerializeField] private GameObject[] _visualPrefabs;

    [Tooltip("（沒有放外觀 Prefab 時）膠囊路人衣服顏色（隨機挑）")]
    [SerializeField] private Color[] _colors =
    {
        new Color(0.85f, 0.35f, 0.3f), new Color(0.3f, 0.55f, 0.85f), new Color(0.95f, 0.8f, 0.3f),
        new Color(0.4f, 0.75f, 0.45f), new Color(0.75f, 0.5f, 0.85f), new Color(0.95f, 0.6f, 0.35f),
    };

    private class Walker
    {
        public Transform Body;
        public Vector3 Target;
        public bool HasTarget;
        public float Pause;
        public float Speed;
        public float StuckTimer;
        public float PivotHeight;   // Body 原點離腳底的高度：膠囊 = 身高一半；路人模型 = 0（原點在腳底）
        public Animator Animator;   // 路人模型的 Animator（膠囊沒有）
    }

    private static readonly int WalkingHash = Animator.StringToHash("Walking");

    private readonly List<Walker> _walkers = new List<Walker>();
    private PhaseManager _phaseManager;
    private Transform _player;
    private bool _visible;

    private void Start()
    {
        if (_area == null)
        {
            Debug.LogWarning("[AmbientPedestrians] 沒有指定走動範圍（_area），不會生成路人。請執行選單 Tools/Smokee/A - 12/03 Demo 前調整。", this);
            enabled = false;
            return;
        }

        PlayerController pc = FindFirstObjectByType<PlayerController>();
        _player = pc != null ? pc.transform : null;

        for (int i = 0; i < _count; i++)
        {
            Walker w = CreateWalker(i);
            if (w != null)
            {
                _walkers.Add(w);
            }
        }

        _phaseManager = PhaseManager.Instance;
        if (_phaseManager != null)
        {
            _phaseManager.OnPhaseChanged += HandlePhaseChanged;
            HandlePhaseChanged(_phaseManager.CurrentPhase);
        }
        else
        {
            SetVisible(true); // 沒有 PhaseManager（測試場景）：一直顯示
        }
    }

    private void OnDestroy()
    {
        if (_phaseManager != null)
        {
            _phaseManager.OnPhaseChanged -= HandlePhaseChanged;
        }
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        SetVisible(phase == GamePhase.Phase1 || phase == GamePhase.Phase2);
    }

    private void SetVisible(bool visible)
    {
        _visible = visible;
        foreach (Walker w in _walkers)
        {
            if (w.Body != null)
            {
                w.Body.gameObject.SetActive(visible);
            }
        }
    }

    private Walker CreateWalker(int index)
    {
        if (!TryRandomPoint(out Vector3 ground))
        {
            Debug.LogWarning("[AmbientPedestrians] 找不到可以放路人的空地，請確認範圍有蓋到地面。", this);
            return null;
        }

        if (_visualPrefabs != null && _visualPrefabs.Length > 0)
        {
            GameObject prefab = _visualPrefabs[index % _visualPrefabs.Length];
            if (prefab != null)
            {
                return CreateModelWalker(index, prefab, ground);
            }
        }

        // 身體：膠囊（CreatePrimitive 的膠囊高 2 公尺，中心在中間）
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Pedestrian_" + (index + 1);
        body.transform.SetParent(transform, true);
        float scaleY = _height / 2f;
        body.transform.localScale = new Vector3(0.5f, scaleY, 0.5f);
        body.transform.position = ground + Vector3.up * (_height / 2f);
        body.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Color color = _colors != null && _colors.Length > 0 ? _colors[Random.Range(0, _colors.Length)] : Color.gray;
        body.GetComponent<Renderer>().material.color = color;

        // 頭：小球（看得出面向，往前一點）
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        Destroy(head.GetComponent<Collider>());
        head.transform.SetParent(body.transform, false);
        head.transform.localScale = new Vector3(0.75f, 0.75f / scaleY * 0.5f, 0.75f);
        head.transform.localPosition = new Vector3(0f, 0.85f, 0.12f);
        head.GetComponent<Renderer>().material.color = new Color(1f, 0.85f, 0.7f);

        return new Walker
        {
            Body = body.transform,
            Speed = Random.Range(_speedRange.x, _speedRange.y),
            Pause = Random.Range(_pauseRange.x, _pauseRange.y),
            PivotHeight = _height / 2f,
        };
    }

    /// <summary>用路人外觀 Prefab 建立一個路人：原點在腳底；加一個看不見的膠囊碰撞體，讓「被擋住就換方向」照舊有效。</summary>
    /// <summary>2026-12-17：身高平衡的縮放倍率（大人 1.55～1.85、小孩 1.1～1.35 公尺）。B 的環境 NPC 也共用。</summary>
    public static float PedestrianHeightFactor(float height)
    {
        if (height <= 0.01f) return 1f;
        bool child = height < 1.3f;
        float target = child ? Mathf.Clamp(height, 1.1f, 1.35f) : Mathf.Clamp(height, 1.55f, 1.85f);
        return target / height;
    }

    private Walker CreateModelWalker(int index, GameObject prefab, Vector3 ground)
    {
        GameObject body = Instantiate(prefab, ground, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
        body.name = "Pedestrian_" + (index + 1);

        // 碰撞體高度依模型實際大小（小朋友比較矮）
        float modelHeight = _height;
        Renderer[] renderers = body.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers)
            {
                bounds.Encapsulate(r.bounds);
            }
            modelHeight = Mathf.Max(0.8f, bounds.max.y - ground.y);
        }
        // 2026-12-17：身高平衡（大人 1.55～1.85 公尺、小孩 1.1～1.35 公尺），太突兀的等比例縮放
        float factor = PedestrianHeightFactor(modelHeight);
        body.transform.localScale *= factor;
        modelHeight *= factor;
        CapsuleCollider capsule = body.AddComponent<CapsuleCollider>();
        capsule.radius = 0.25f / factor;
        capsule.height = modelHeight / factor;
        capsule.center = new Vector3(0f, modelHeight / factor / 2f, 0f);

        Animator animator = body.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false; // 移動由這支程式控制
        }

        return new Walker
        {
            Body = body.transform,
            Speed = Random.Range(_speedRange.x, _speedRange.y),
            Pause = Random.Range(_pauseRange.x, _pauseRange.y),
            PivotHeight = 0f,
            Animator = animator,
        };
    }

    /// <summary>路人模型走路／停下的動畫切換（暫時用素材包動畫控制器的 Walking 開關，ANI01–05 完成後再換）。</summary>
    private static void SetWalking(Walker w, bool walking)
    {
        if (w.Animator == null || !w.Animator.isActiveAndEnabled || w.Animator.runtimeAnimatorController == null)
        {
            return;
        }
        foreach (AnimatorControllerParameter p in w.Animator.parameters)
        {
            if (p.nameHash == WalkingHash && p.type == AnimatorControllerParameterType.Bool)
            {
                w.Animator.SetBool(WalkingHash, walking);
                return;
            }
        }
    }

    private void Update()
    {
        if (!_visible)
        {
            return;
        }
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null && gameManager.State != GameState.Playing)
        {
            foreach (Walker w in _walkers)
            {
                SetWalking(w, false); // 對話、過場時站著，不要原地踏步
            }
            return;
        }

        float dt = Time.deltaTime;
        foreach (Walker w in _walkers)
        {
            if (w.Body != null)
            {
                SetWalking(w, UpdateWalker(w, dt));
            }
        }
    }

    /// <summary>移動一個路人一幀；回傳這一幀有沒有往前走（路人模型用來切換走路／待機動畫）。</summary>
    private bool UpdateWalker(Walker w, float dt)
    {
        if (!w.HasTarget)
        {
            w.Pause -= dt;
            if (w.Pause > 0f)
            {
                return false;
            }
            if (!TryRandomPoint(out w.Target))
            {
                w.Pause = 1f;
                return false;
            }
            w.HasTarget = true;
            w.StuckTimer = 0f;
        }

        Vector3 feet = w.Body.position - Vector3.up * w.PivotHeight;
        Vector3 to = w.Target - feet;
        to.y = 0f;
        if (to.magnitude <= 0.3f)
        {
            FinishLeg(w);
            return false;
        }
        Vector3 dir = to.normalized;

        // 任何小故事場景都禁止隨機路人進入（已經在裡面的可以往外走）
        if (StoryLocationController.IsInsideAnyStoryArea(feet + dir * 0.7f, 1.8f) && !StoryLocationController.IsInsideAnyStoryArea(feet, 1.8f))
        {
            FinishLeg(w);
            return false;
        }

        if (IsBlocked(w.Body, feet, dir))
        {
            w.StuckTimer += dt;
            if (w.StuckTimer > 0.4f)
            {
                FinishLeg(w);
            }
            return false;
        }

        Vector3 nextFeet = feet + dir * Mathf.Min(w.Speed * dt, to.magnitude);
        // 2026-12-17：參考高度改用範圍物件（街道）的高度，不用自己腳底，避免一旦踩上籬笆、樹叢就一直浮在上面
        float streetY = _area != null ? _area.position.y : feet.y;
        if (TryStreetSurface(nextFeet + Vector3.up * 1.2f, 6f, w.Body, out Vector3 ground) && Mathf.Abs(ground.y - streetY) < 0.8f)
        {
            nextFeet.y = ground.y;
        }
        w.Body.position = nextFeet + Vector3.up * w.PivotHeight;
        w.Body.rotation = Quaternion.Slerp(w.Body.rotation, Quaternion.LookRotation(dir), dt * 6f);
        return true;
    }

    private void FinishLeg(Walker w)
    {
        w.HasTarget = false;
        w.Pause = Random.Range(_pauseRange.x, _pauseRange.y);
    }

    /// <summary>前方（腳邊與胸口兩個高度）有沒有東西擋住：牆、樹叢、車、玩家、其他路人。</summary>
    private bool IsBlocked(Transform body, Vector3 feet, Vector3 dir)
    {
        float[] heights = { 0.35f, 1.1f };
        foreach (float h in heights)
        {
            foreach (RaycastHit hit in Physics.SphereCastAll(feet + Vector3.up * h, 0.3f, dir, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == body || hit.transform.IsChildOf(body))
                {
                    continue;
                }
                if (hit.normal.y > 0.7f)
                {
                    continue; // 地面、坡道不算
                }
                if (hit.distance > 0f && hit.point.y < feet.y + 0.2f)
                {
                    continue; // 2026-12-20：人行道邊緣的小高低差可以直接走上去
                }
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 在路人走動範圍內隨機找一個可以站的平地點（12/16 新增）。
    /// B26 街道環境 NPC（AmbientNpcWanderAndIdle）用這個和路人走同一塊範圍；找不到或沒設範圍時回傳 false。
    /// </summary>
    public bool TryGetRandomWalkPoint(out Vector3 point)
    {
        if (_area == null)
        {
            point = Vector3.zero;
            return false;
        }
        return TryRandomPoint(out point);
    }

    /// <summary>在範圍內隨機找一個平地點（和範圍物件同高度附近、上方沒東西）。</summary>
    private bool TryRandomPoint(out Vector3 point)
    {
        for (int i = 0; i < 25; i++)
        {
            Vector3 local = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f));
            Vector3 world = _area.TransformPoint(local);
            world.y = _area.position.y + 2.5f;
            if (!TryStreetSurface(world, 6f, null, out Vector3 ground))
            {
                continue;
            }
            if (Mathf.Abs(ground.y - _area.position.y) > 1.5f)
            {
                continue; // 打到屋頂、車頂
            }
            if (Physics.CheckCapsule(ground + Vector3.up * 0.5f, ground + Vector3.up * (_height - 0.3f), 0.35f, ~0, QueryTriggerInteraction.Ignore))
            {
                continue; // 有東西佔住
            }
            if (_player != null && (ground - _player.position).sqrMagnitude < 4f)
            {
                continue;
            }
            if (StoryLocationController.IsInsideAnyStoryArea(ground, 2.0f))
            {
                continue; // 不可生成或走到任何小故事場景裡面
            }
            bool tooCloseToOther = false;
            for (int j = 0; j < _walkers.Count; j++)
            {
                if (_walkers[j].Body == null) continue;
                Vector3 diff = _walkers[j].Body.position - ground;
                diff.y = 0f;
                if (diff.sqrMagnitude < 16f) // 至少間隔 4 公尺，避免路人擠在一起
                {
                    tooCloseToOther = true;
                    break;
                }
            }
            if (tooCloseToOther)
            {
                continue;
            }
            point = ground;
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    /// <summary>
    /// （2026-12-20 新增，B 的環境 NPC 也共用）從 above 往下找「看得到的路面」。
    /// 馬路、人行道下面還鋪著一層外圍草皮：最低的那層是草皮，比它高不到 0.3 公尺的平面裡最高的才是路面
    /// （人行道高約 0.25 公尺）；籬笆、樹叢、車頂更高，不會被選到。
    /// </summary>
    public static bool TryStreetSurface(Vector3 above, float distance, Transform ignore, out Vector3 ground)
    {
        const float surfaceBand = 0.3f;
        RaycastHit[] hits = Physics.RaycastAll(above, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore);
        float lowest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (IsFloor(hit, ignore)) lowest = Mathf.Min(lowest, hit.point.y);
        }

        ground = above;
        float best = float.MinValue;
        foreach (RaycastHit hit in hits)
        {
            if (IsFloor(hit, ignore) && hit.point.y <= lowest + surfaceBand && hit.point.y > best)
            {
                best = hit.point.y;
                ground = hit.point;
            }
        }
        return best > float.MinValue;
    }

    private static bool IsFloor(RaycastHit hit, Transform ignore)
    {
        return hit.normal.y >= 0.7f && (ignore == null || !hit.transform.IsChildOf(ignore));
    }

    private void OnDrawGizmos()
    {
        if (_area == null)
        {
            return;
        }
        Gizmos.color = Color.cyan;
        Gizmos.matrix = Matrix4x4.TRS(_area.position, _area.rotation, _area.lossyScale);
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
        Gizmos.matrix = Matrix4x4.identity;
    }

    private void OnValidate()
    {
        _count = Mathf.Max(0, _count);
        _height = Mathf.Max(0.5f, _height);
        _speedRange.x = Mathf.Max(0f, _speedRange.x);
        _speedRange.y = Mathf.Max(_speedRange.x, _speedRange.y);
        _pauseRange.x = Mathf.Max(0f, _pauseRange.x);
        _pauseRange.y = Mathf.Max(_pauseRange.x, _pauseRange.y);
    }
}
