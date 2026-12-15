using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 淨化特效的播放元件（A，掛在 Player 上；由選單「Tools/Smokee/A - V 淨化特效：掛到 Player 與教學標記」加上）。
/// 監聽現成事件，在正確位置播放特效，並用物件池重複使用特效物件（連打不會一直產生新物件）：
/// - V05 命中：PlayerAttack.OnHitResolved。打中菸怪 1 倍；近戰打中 BOSS 1.5 倍；噴霧打中 BOSS 1 倍。
///   打不動（Blocked，例如拒絕期間的菸怪、BOSS 在天上）不播。揮空不會觸發這個事件。
/// - V11 噴霧：PlayerEffects.OnSprayFired（冷卻中、被鎖住時不會觸發）。第三人稱從噴霧瓶口噴出；
///   第一人稱（看不到手和瓶子）從鏡頭右下前方噴出、縮小。方向朝噴霧的終點。
/// - V12 貼片：PlayerEffects.OnItemUsed(NicotinePatch)（只有真的用掉才觸發：數量 0、第三階段前、滿血都不會）。
///   身上光點跟著玩家移動，並播放畫面邊緣綠光 HealEdgeGlow。
/// 暫停（Esc）、中斷狀態（對話、小互動、道具取得畫面、傳送）、結算時不播放新的特效；
/// 已經在播的特效使用一般遊戲時間，暫停時停住、頓幀時變慢。
/// V07 教學發光不在這裡（見 TutorialGlow）。
/// </summary>
[DisallowMultipleComponent]
public class PurifyFxSpawner : MonoBehaviour
{
    [Header("特效 Prefab（VFX/Purify/）")]
    [Tooltip("V05 命中 FX_PurifyHit")]
    [SerializeField] private PurifyFx _hitPrefab;

    [Tooltip("V11 噴霧 FX_SprayMist")]
    [SerializeField] private PurifyFx _sprayPrefab;

    [Tooltip("V12 貼片回血 FX_PatchHeal")]
    [SerializeField] private PurifyFx _patchPrefab;

    [Tooltip("V12 畫面邊緣綠光（同一個 Player 上的 HealEdgeGlow）；留空會自動尋找")]
    [SerializeField] private HealEdgeGlow _healEdgeGlow;

    [Header("V05 命中大小")]
    [Tooltip("打中菸怪的大小倍率")]
    [SerializeField] private float _monsterHitScale = 1f;

    [Tooltip("近戰打中 BOSS 的大小倍率")]
    [SerializeField] private float _bossMeleeHitScale = 1.5f;

    [Tooltip("噴霧打中 BOSS 的大小倍率")]
    [SerializeField] private float _bossSprayHitScale = 1f;

    [Header("V11 噴霧位置")]
    [Tooltip("第一人稱時，噴霧從鏡頭往右幾公尺")]
    [SerializeField] private float _firstPersonRight = 0.25f;

    [Tooltip("第一人稱時，噴霧從鏡頭往下幾公尺")]
    [SerializeField] private float _firstPersonDown = 0.22f;

    [Tooltip("第一人稱時，噴霧從鏡頭往前幾公尺（太近會擋視線）")]
    [SerializeField] private float _firstPersonForward = 0.8f;

    [Tooltip("第一人稱時的噴霧大小倍率（縮小才不會擋住畫面）")]
    [SerializeField] private float _firstPersonSprayScale = 0.6f;

    [Tooltip("第三人稱時的噴霧大小倍率")]
    [SerializeField] private float _thirdPersonSprayScale = 1f;

    [Header("物件池")]
    [Tooltip("每種特效最多同時存在幾個；超過時重複使用最早的那個")]
    [SerializeField] private int _maxPerEffect = 12;

    private PlayerAttack _attack;
    private PlayerEffects _effects;
    private PlayerController _controller;
    private PlayerHandProps _handProps;
    private Transform _poolRoot;

    private readonly Dictionary<PurifyFx, Pool> _pools = new Dictionary<PurifyFx, Pool>();
    private PurifyFx _activePatch;

    private class Pool
    {
        public readonly Queue<PurifyFx> Idle = new Queue<PurifyFx>();
        public readonly List<PurifyFx> Active = new List<PurifyFx>();
    }

    /// <summary>目前在物件池裡（播放中 + 待命）的特效物件總數，測試「連打後物件沒有越來越多」用。</summary>
    public int PooledObjectCount
    {
        get
        {
            int count = 0;
            foreach (Pool p in _pools.Values)
            {
                count += p.Idle.Count + p.Active.Count;
            }
            return count;
        }
    }

    private void Awake()
    {
        _attack = GetComponent<PlayerAttack>();
        _effects = GetComponent<PlayerEffects>();
        _controller = GetComponent<PlayerController>();
        _handProps = GetComponentInChildren<PlayerHandProps>(true);
        if (_healEdgeGlow == null)
        {
            _healEdgeGlow = GetComponent<HealEdgeGlow>();
        }
    }

    private void OnEnable()
    {
        if (_attack != null) _attack.OnHitResolved += HandleHitResolved;
        if (_effects != null)
        {
            _effects.OnSprayFired += HandleSprayFired;
            _effects.OnItemUsed += HandleItemUsed;
        }
    }

    private void OnDisable()
    {
        if (_attack != null) _attack.OnHitResolved -= HandleHitResolved;
        if (_effects != null)
        {
            _effects.OnSprayFired -= HandleSprayFired;
            _effects.OnItemUsed -= HandleItemUsed;
        }
    }

    private void OnDestroy()
    {
        if (_poolRoot != null)
        {
            Destroy(_poolRoot.gameObject);
        }
    }

    private void LateUpdate()
    {
        // V12 身上的特效跟著玩家（不直接放進玩家底下，避免玩家物件的縮放影響粒子大小）
        if (_activePatch != null)
        {
            if (_activePatch.IsPlaying && _activePatch.gameObject.activeSelf)
            {
                _activePatch.transform.position = transform.position;
            }
            else
            {
                _activePatch = null;
            }
        }
    }

    /// <summary>現在能不能播放新的特效：遊戲進行中、沒有暫停、沒有中斷（沒有 GameManager 的測試場景一律可以）。</summary>
    public static bool CanPlayNewEffects()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            return Time.timeScale > 0f;
        }
        return gm.State == GameState.Playing && !gm.IsInterrupted;
    }

    // ───────────── V05 ─────────────

    private void HandleHitResolved(HitInfo info)
    {
        if (info.Blocked || _hitPrefab == null || !CanPlayNewEffects())
        {
            return;
        }

        Vector3 point = info.Point;
        if (point == Vector3.zero && info.TargetComponent != null)
        {
            point = info.TargetComponent.transform.position + Vector3.up * 0.8f;
        }

        float scale = _monsterHitScale;
        if (info.IsBoss)
        {
            scale = info.Source == DamageSource.Spray ? _bossSprayHitScale : _bossMeleeHitScale;
        }

        Quaternion rotation = info.Direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(info.Direction) : Quaternion.identity;
        Spawn(_hitPrefab, point, rotation, scale);
    }

    // ───────────── V11 ─────────────

    private void HandleSprayFired(Vector3 start, Vector3 end, bool hitBoss)
    {
        if (_sprayPrefab == null || !CanPlayNewEffects())
        {
            return;
        }

        Vector3 origin = start;
        float scale = _thirdPersonSprayScale;
        bool firstPerson = _controller != null && _controller.IsFirstPerson;
        Camera cam = Camera.main;

        if (firstPerson && cam != null)
        {
            Transform c = cam.transform;
            origin = c.position + c.right * _firstPersonRight - c.up * _firstPersonDown + c.forward * _firstPersonForward;
            scale = _firstPersonSprayScale;
        }
        else
        {
            Transform muzzle = _handProps != null ? _handProps.SprayMuzzle : null;
            if (muzzle != null && muzzle.gameObject.activeInHierarchy)
            {
                origin = muzzle.position;
            }
        }

        Vector3 dir = end - origin;
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = cam != null ? cam.transform.forward : transform.forward;
        }
        Spawn(_sprayPrefab, origin, Quaternion.LookRotation(dir.normalized), scale);
    }

    // ───────────── V12 ─────────────

    private void HandleItemUsed(ItemType item)
    {
        if (item != ItemType.NicotinePatch || !CanPlayNewEffects())
        {
            return;
        }

        if (_patchPrefab != null)
        {
            _activePatch = Spawn(_patchPrefab, transform.position, Quaternion.identity, 1f);
        }
        if (_healEdgeGlow != null)
        {
            _healEdgeGlow.Play();
        }
    }

    // ───────────── 物件池 ─────────────

    /// <summary>
    /// 從物件池取出一個特效，在指定位置與方向播放一次（scale = 大小倍率）。
    /// 給之後的 V13、V14 共用。遊戲暫停或中斷時請先用 CanPlayNewEffects() 判斷。
    /// </summary>
    public PurifyFx Spawn(PurifyFx prefab, Vector3 position, Quaternion rotation, float scale)
    {
        if (prefab == null)
        {
            return null;
        }

        if (_poolRoot == null)
        {
            _poolRoot = new GameObject("PurifyFxPool").transform; // 放在場景最上層，不受玩家縮放影響
        }

        if (!_pools.TryGetValue(prefab, out Pool pool))
        {
            pool = new Pool();
            _pools.Add(prefab, pool);
        }

        PurifyFx fx = null;
        while (pool.Idle.Count > 0 && fx == null)
        {
            fx = pool.Idle.Dequeue(); // 場景重新載入等情況可能已被刪除
        }

        if (fx == null)
        {
            pool.Active.RemoveAll(x => x == null);
            if (pool.Active.Count >= Mathf.Max(1, _maxPerEffect))
            {
                fx = pool.Active[0]; // 重複使用最早的那個
                pool.Active.RemoveAt(0);
                fx.gameObject.SetActive(false);
            }
            else
            {
                fx = Instantiate(prefab, _poolRoot);
                fx.gameObject.SetActive(false);
                fx.OnFinished += x => Release(pool, x);
            }
        }

        fx.transform.SetPositionAndRotation(position, rotation);
        fx.gameObject.SetActive(true);
        fx.Play(scale);
        pool.Active.Add(fx);
        return fx;
    }

    private static void Release(Pool pool, PurifyFx fx)
    {
        pool.Active.Remove(fx);
        if (fx == null)
        {
            return;
        }
        fx.gameObject.SetActive(false);
        pool.Idle.Enqueue(fx);
    }
}
