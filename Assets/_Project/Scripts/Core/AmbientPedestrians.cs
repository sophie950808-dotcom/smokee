using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 街上隨機走動的路人（12/03 新增，純裝飾）：第一、二階段在 _area 範圍內生成幾個膠囊路人，
/// 隨機找點走過去、被擋住就換目的地；其他階段（開場、教學、第三階段、結局）藏起來。
/// 路人不能被攻擊、不影響淨化進度，也不保存任何遊戲狀態。只聽 PhaseManager.OnPhaseChanged。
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
    [Tooltip("路人衣服顏色（隨機挑）")]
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
    }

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
        };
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
            return;
        }

        float dt = Time.deltaTime;
        foreach (Walker w in _walkers)
        {
            if (w.Body != null)
            {
                UpdateWalker(w, dt);
            }
        }
    }

    private void UpdateWalker(Walker w, float dt)
    {
        if (!w.HasTarget)
        {
            w.Pause -= dt;
            if (w.Pause > 0f)
            {
                return;
            }
            if (!TryRandomPoint(out w.Target))
            {
                w.Pause = 1f;
                return;
            }
            w.HasTarget = true;
            w.StuckTimer = 0f;
        }

        Vector3 feet = w.Body.position - Vector3.up * (_height / 2f);
        Vector3 to = w.Target - feet;
        to.y = 0f;
        if (to.magnitude <= 0.3f)
        {
            FinishLeg(w);
            return;
        }
        Vector3 dir = to.normalized;

        if (IsBlocked(w.Body, feet, dir))
        {
            w.StuckTimer += dt;
            if (w.StuckTimer > 0.4f)
            {
                FinishLeg(w);
            }
            return;
        }

        Vector3 nextFeet = feet + dir * Mathf.Min(w.Speed * dt, to.magnitude);
        if (TryGround(nextFeet + Vector3.up * 1.2f, w.Body, feet.y, out Vector3 ground) && Mathf.Abs(ground.y - feet.y) < 0.6f)
        {
            nextFeet.y = ground.y;
        }
        w.Body.position = nextFeet + Vector3.up * (_height / 2f);
        w.Body.rotation = Quaternion.Slerp(w.Body.rotation, Quaternion.LookRotation(dir), dt * 6f);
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
                return true;
            }
        }
        return false;
    }

    /// <summary>在範圍內隨機找一個平地點（和範圍物件同高度附近、上方沒東西）。</summary>
    private bool TryRandomPoint(out Vector3 point)
    {
        for (int i = 0; i < 25; i++)
        {
            Vector3 local = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f));
            Vector3 world = _area.TransformPoint(local);
            world.y = _area.position.y + 2.5f;
            if (!TryGround(world, null, _area.position.y, out Vector3 ground))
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
            point = ground;
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    /// <summary>往下找平地，挑高度最接近 referenceY 的那個（避免站到樹叢、車頂上）。</summary>
    private static bool TryGround(Vector3 from, Transform ignore, float referenceY, out Vector3 ground)
    {
        float best = float.MaxValue;
        ground = Vector3.zero;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(from, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (ignore != null && hit.transform.IsChildOf(ignore))
            {
                continue;
            }
            if (hit.normal.y < 0.7f)
            {
                continue;
            }
            float diff = Mathf.Abs(hit.point.y - referenceY);
            if (diff < best)
            {
                best = diff;
                ground = hit.point;
                found = true;
            }
        }
        return found;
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
