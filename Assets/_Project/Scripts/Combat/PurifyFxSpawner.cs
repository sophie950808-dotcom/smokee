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
/// - V13 口嚼錠：PlayerEffects.OnGumUsed（只有真的用掉才觸發：數量 0、第三階段前都不會）。
///   玩家腳下的地面擴散一圈淡青光環，約 0.5 秒擴大到實際的清除半徑（OnGumUsed 傳進來的半徑）後淡出；
///   每個被清掉的煙霧區位置（ClearableSmoke.OnSmokeCleared）冒出一小團白色光點。附近沒有煙霧區時只播光環。
/// - V14 捏熄菸蒂：故事一 StoryLocationController.OnPlayerSnuff、第三階段 SmokerNPC.OnAnySnuffed（QTE 成功）。
///   在吸菸者手上那支香菸的菸頭位置（HeldCigarette.OnAnyDropped 傳來的 SmokePoint）迸出小火星＋一縷細煙；
///   吸菸者身上沒有 HeldCigarette 時，改用吸菸者身上的備用位置。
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
    // 2026-12-17：噴霧加大（改欄位名，舊 Prefab 存的 0.6／1 不再生效）
    [SerializeField] private float _firstPersonSprayScaleV2 = 1f;

    [Tooltip("第三人稱時的噴霧大小倍率")]
    [SerializeField] private float _thirdPersonSprayScaleV2 = 1.8f;

    [Header("V13 口嚼錠清除")]
    [Tooltip("V13 地面擴散光環 FX_GumClearRing")]
    [SerializeField] private PurifyFx _gumRingPrefab;

    [Tooltip("V13 被清掉的煙霧區冒出的白色光點 FX_GumClearPuff")]
    [SerializeField] private PurifyFx _gumPuffPrefab;

    [Tooltip("光環從腳下擴散到清除範圍要幾秒。改大 = 擴散得慢、比較柔和；改小 = 一下子就擴散出去")]
    [Min(0.1f)]
    [SerializeField] private float _gumRingExpandSeconds = 0.5f;

    [Tooltip("光環最後的半徑 = 口嚼錠清除半徑 × 這個倍率。1 = 剛好等於清除範圍（建議不要改）")]
    [Range(0.2f, 1.5f)]
    [SerializeField] private float _gumRingRadiusScale = 1f;

    [Tooltip("煙霧區位置的白色光點大小倍率。改大 = 光點團更大、散得更開；改小 = 更小更集中")]
    [Range(0.2f, 3f)]
    [SerializeField] private float _gumPuffScale = 1f;

    [Tooltip("白色光點從煙霧區中心往上幾公尺的地方冒出")]
    [SerializeField] private float _gumPuffHeight = 0.4f;

    [Header("V14 捏熄菸蒂")]
    [Tooltip("V14 火星＋細煙 FX_SnuffSpark")]
    [SerializeField] private PurifyFx _snuffPrefab;

    [Tooltip("捏熄特效大小倍率。改大 = 火星飛得更開、煙更粗；改小 = 更小更細")]
    [Range(0.2f, 3f)]
    [SerializeField] private float _snuffScale = 1f;

    [Tooltip("故事一玩家捏熄爸爸的菸時播放")]
    [SerializeField] private bool _snuffInStory = true;

    [Tooltip("第三階段 QTE 捏熄吸菸 NPC 的菸時播放")]
    [SerializeField] private bool _snuffInPhase3 = true;

    [Tooltip("吸菸者身上找不到香菸（HeldCigarette）時，改在吸菸者身上的這個位置播放（吸菸者自己的座標：右、上、前，公尺）")]
    [SerializeField] private Vector3 _snuffFallbackOffset = new Vector3(0.28f, 1.35f, 0.35f);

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

    // 同一幀內收到的「煙霧區被清掉」「香菸開始掉落」，等口嚼錠／捏熄通知來時使用；LateUpdate 清空
    private readonly List<Vector3> _clearedSmokePositions = new List<Vector3>();
    private readonly List<DroppedCigarette> _recentDrops = new List<DroppedCigarette>();
    private readonly RaycastHit[] _groundHits = new RaycastHit[16];

    private const float GumRingBaseExpandSeconds = 0.5f; // FX_GumClearRing 預設 0.5 秒擴散完（產生器的設定）

    private struct DroppedCigarette
    {
        public Transform Holder;
        public Vector3 Tip;
    }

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
            _effects.OnGumUsed += HandleGumUsed;
        }
        ClearableSmoke.OnSmokeCleared += HandleSmokeCleared;
        HeldCigarette.OnAnyDropped += HandleCigaretteDropped;
        StoryLocationController.OnPlayerSnuff += HandleStorySnuff;
        SmokerNPC.OnAnySnuffed += HandleSmokerSnuffed;
    }

    private void OnDisable()
    {
        if (_attack != null) _attack.OnHitResolved -= HandleHitResolved;
        if (_effects != null)
        {
            _effects.OnSprayFired -= HandleSprayFired;
            _effects.OnItemUsed -= HandleItemUsed;
            _effects.OnGumUsed -= HandleGumUsed;
        }
        ClearableSmoke.OnSmokeCleared -= HandleSmokeCleared;
        HeldCigarette.OnAnyDropped -= HandleCigaretteDropped;
        StoryLocationController.OnPlayerSnuff -= HandleStorySnuff;
        SmokerNPC.OnAnySnuffed -= HandleSmokerSnuffed;
        _clearedSmokePositions.Clear();
        _recentDrops.Clear();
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

        // 只保留同一幀的紀錄：不是口嚼錠清掉的煙霧區、不是捏熄造成的香菸掉落（走開、暈倒）都丟掉
        _clearedSmokePositions.Clear();
        _recentDrops.Clear();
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
        float scale = _thirdPersonSprayScaleV2;
        bool firstPerson = _controller != null && _controller.IsFirstPerson;
        Camera cam = Camera.main;

        if (firstPerson && cam != null)
        {
            Transform c = cam.transform;
            // 2026-12-17：噴霧拿在左手時，第一人稱的噴霧從左邊出來
            float side = _handProps != null && _handProps.ItemsInLeftHand ? -1f : 1f;
            origin = c.position + c.right * (_firstPersonRight * side) - c.up * _firstPersonDown + c.forward * _firstPersonForward;
            scale = _firstPersonSprayScaleV2;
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

    // ───────────── V13 ─────────────

    private void HandleSmokeCleared(Vector3 position)
    {
        _clearedSmokePositions.Add(position);
    }

    private void HandleGumUsed(Vector3 center, float radius, int clearedCount)
    {
        // ClearableSmoke.OnSmokeCleared 在這之前（同一幀）已經把被清掉的位置送來了
        List<Vector3> cleared = new List<Vector3>(_clearedSmokePositions);
        _clearedSmokePositions.Clear();

        if (!CanPlayNewEffects())
        {
            return;
        }

        if (_gumRingPrefab != null && radius > 0f)
        {
            float timeScale = _gumRingExpandSeconds / GumRingBaseExpandSeconds;
            Spawn(_gumRingPrefab, FindGround(center), Quaternion.identity, radius * _gumRingRadiusScale, timeScale);
        }

        if (_gumPuffPrefab != null)
        {
            float sqrRadius = radius * radius + 0.01f;
            foreach (Vector3 p in cleared)
            {
                if ((p - center).sqrMagnitude <= sqrRadius) // 保險：只在這次清除範圍內的位置播
                {
                    Spawn(_gumPuffPrefab, p + Vector3.up * _gumPuffHeight, Quaternion.identity, _gumPuffScale);
                }
            }
        }
    }

    /// <summary>從 point 往下找地面（略過 Trigger 與玩家自己）。找不到就用 point。</summary>
    private Vector3 FindGround(Vector3 point)
    {
        Vector3 origin = point + Vector3.up * 1f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 4f, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Vector3 result = point;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _groundHits[i];
            if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
            {
                continue;
            }
            nearest = hit.distance;
            result = hit.point;
        }
        return result;
    }

    // ───────────── V14 ─────────────

    private void HandleCigaretteDropped(HeldCigarette cigarette, Transform holder, Vector3 tip)
    {
        _recentDrops.Add(new DroppedCigarette { Holder = holder, Tip = tip });
    }

    private void HandleStorySnuff(Transform smoker)
    {
        if (_snuffInStory)
        {
            PlaySnuff(smoker);
        }
    }

    private void HandleSmokerSnuffed(SmokerNPC smoker)
    {
        if (_snuffInPhase3 && smoker != null)
        {
            PlaySnuff(smoker.transform);
        }
    }

    private void PlaySnuff(Transform smoker)
    {
        if (_snuffPrefab == null || smoker == null || !CanPlayNewEffects())
        {
            return;
        }

        // 捏熄通知是在 HeldCigarette.DropAllUnder(吸菸者) 之後發出的，所以這一幀已經收到這位吸菸者的香菸了
        bool played = false;
        foreach (DroppedCigarette drop in _recentDrops)
        {
            if (drop.Holder != null && (drop.Holder == smoker || drop.Holder.IsChildOf(smoker)))
            {
                Spawn(_snuffPrefab, drop.Tip, Quaternion.identity, _snuffScale);
                played = true;
            }
        }

        if (!played)
        {
            Spawn(_snuffPrefab, smoker.TransformPoint(_snuffFallbackOffset), Quaternion.identity, _snuffScale);
        }
    }

    // ───────────── 物件池 ─────────────

    /// <summary>
    /// 從物件池取出一個特效，在指定位置與方向播放一次（scale = 大小倍率）。
    /// 遊戲暫停或中斷時請先用 CanPlayNewEffects() 判斷。
    /// </summary>
    public PurifyFx Spawn(PurifyFx prefab, Vector3 position, Quaternion rotation, float scale)
    {
        return Spawn(prefab, position, rotation, scale, 1f);
    }

    /// <summary>
    /// （V13）同上，另外指定這次的時間倍率 timeScale（粒子存活時間、發射時間一起乘上；2 = 慢一倍）。
    /// </summary>
    public PurifyFx Spawn(PurifyFx prefab, Vector3 position, Quaternion rotation, float scale, float timeScale)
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
        fx.Play(scale, timeScale);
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
