using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 故事結束後吸菸室進駐與「不穿模走最短路徑前往吸菸室」控制器（#11）：
/// - 故事一（爸爸）、故事二（朋友 A）、故事三（阿公）被說服後，會從現場門口起沿著最短無碰撞路徑（避開建築／家具／樹木）
///   一路播走路動畫自己走進玻璃吸菸室站定位並開始抽菸！
/// - 若透過開發者跳關（Shift+8／9）直接跳過前段故事，也會自動把已完成故事的角色放進吸菸室。
/// - 進入第三階段（BOSS 撞破吸菸室）時自動隱藏室內替身，交棒給正式的 4 位 SmokerNPC。
/// </summary>
public class SmokingRoomOccupants : MonoBehaviour
{
    public static SmokingRoomOccupants Instance { get; private set; }

    private PhaseManager _boundPhaseManager;
    private Transform _smokingRoom;
    private float _pollTimer;
    private readonly Dictionary<int, GameObject> _occupants = new Dictionary<int, GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("SmokingRoomOccupants_Auto");
        DontDestroyOnLoad(go);
        go.AddComponent<SmokingRoomOccupants>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindPhaseManager();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnbindPhaseManager();
        if (Instance == this) Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnbindPhaseManager();
        _smokingRoom = null;
        ClearOccupants();
    }

    private void Update()
    {
        if (_boundPhaseManager == null && PhaseManager.Instance != null)
        {
            _boundPhaseManager = PhaseManager.Instance;
            _boundPhaseManager.OnStoryStateChanged += HandleStoryStateChanged;
            _boundPhaseManager.OnPhaseChanged += HandlePhaseChanged;
            SyncAlreadyCompletedStories();
        }

        if (_boundPhaseManager != null)
        {
            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer >= 0.5f)
            {
                _pollTimer = 0f;
                SyncAlreadyCompletedStories();
            }
        }
    }

    private void UnbindPhaseManager()
    {
        if (_boundPhaseManager == null) return;
        _boundPhaseManager.OnStoryStateChanged -= HandleStoryStateChanged;
        _boundPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
        _boundPhaseManager = null;
    }

    private void SyncAlreadyCompletedStories()
    {
        if (_boundPhaseManager == null) return;
        if (_boundPhaseManager.CurrentPhase == GamePhase.Phase3 || _boundPhaseManager.CurrentPhase == GamePhase.Ending)
            return;

        for (int i = 0; i < 3; i++)
        {
            if (_boundPhaseManager.GetStoryState(i) == StoryState.Completed)
            {
                SpawnOccupantDirectlyInRoom(i);
            }
        }
    }

    private void HandleStoryStateChanged(int zeroBasedStoryIndex, StoryState state)
    {
        if (state != StoryState.Completed) return;
        SpawnOccupantDirectlyInRoom(zeroBasedStoryIndex);
    }

    /// <summary>由 StoryLocationController 呼叫：從故事現場門口接棒，沿著最短無碰撞路徑一路走進吸菸室！</summary>
    public void SpawnWalkingOccupant(int zeroBasedStoryIndex, Vector3 startWorldPos, Quaternion startWorldRot)
    {
        if (zeroBasedStoryIndex < 0 || zeroBasedStoryIndex > 2) return;
        Transform sr = ResolveSmokingRoom();
        if (sr == null) return;

        // 若原本已有同編號的佔位物件，先清掉換成會自己走進去的正式行走替身
        if (_occupants.TryGetValue(zeroBasedStoryIndex, out GameObject old) && old != null)
        {
            Destroy(old);
        }

        Vector3 destPos = ComputeIndoorSlotPosition(sr, zeroBasedStoryIndex);
        Quaternion destRot = ComputeNaturalIndoorRotation(sr, zeroBasedStoryIndex);

        string[] labels = { "Occupant_Dad", "Occupant_FriendA", "Occupant_Grandpa" };
        string[] smokerSourceNames = { "SmokerNPC_Dad", "SmokerNPC_FriendA", "SmokerNPC_Grandpa" };

        GameObject walker = CreateStandInVisual(smokerSourceNames[zeroBasedStoryIndex], labels[zeroBasedStoryIndex], startWorldPos, startWorldRot, startSmokingImmediately: false);
        if (walker == null) return;

        SmokerWalkToRoomAgent agent = walker.AddComponent<SmokerWalkToRoomAgent>();
        agent.Initialize(destPos, destRot, sr);

        _occupants[zeroBasedStoryIndex] = walker;
        Debug.Log($"[SmokingRoomOccupants] {labels[zeroBasedStoryIndex]} 已從現場出發，正沿無碰撞最短路徑前往吸菸室！");
    }

    private void SpawnOccupantDirectlyInRoom(int zeroBasedStoryIndex)
    {
        if (zeroBasedStoryIndex < 0 || zeroBasedStoryIndex > 2) return;
        if (_occupants.TryGetValue(zeroBasedStoryIndex, out GameObject existing) && existing != null) return;

        Transform sr = ResolveSmokingRoom();
        if (sr == null) return;

        Vector3 destPos = ComputeIndoorSlotPosition(sr, zeroBasedStoryIndex);
        Quaternion destRot = ComputeNaturalIndoorRotation(sr, zeroBasedStoryIndex);

        string[] labels = { "Occupant_Dad", "Occupant_FriendA", "Occupant_Grandpa" };
        string[] smokerSourceNames = { "SmokerNPC_Dad", "SmokerNPC_FriendA", "SmokerNPC_Grandpa" };

        GameObject visual = CreateStandInVisual(smokerSourceNames[zeroBasedStoryIndex], labels[zeroBasedStoryIndex], destPos, destRot, startSmokingImmediately: true);
        if (visual != null)
        {
            _occupants[zeroBasedStoryIndex] = visual;
            Debug.Log($"[SmokingRoomOccupants] {labels[zeroBasedStoryIndex]} 已進駐吸菸室（{destPos}）");
        }
    }

    /// <summary>讓吸菸室裡的三人自然微側身面向室內中央／門口與彼此，不再全部整齊背對玩家盯牆。</summary>
    private static Quaternion ComputeNaturalIndoorRotation(Transform sr, int zeroBasedStoryIndex)
    {
        // SmokingRoom 門口在 +Z 側（玩家走進來面對 -Z），0° = 面向門口，左右微轉形成自然聊天／放鬆抽菸站姿
        float[] naturalYaws = { 42f, -22f, -48f };
        int idx = Mathf.Clamp(zeroBasedStoryIndex, 0, naturalYaws.Length - 1);
        Transform modelRoot = FindSmokingRoomModelRoot(sr);
        Quaternion baseRot = modelRoot != null ? modelRoot.rotation : sr.rotation;
        return baseRot * Quaternion.Euler(0f, naturalYaws[idx], 0f);
    }

    private Vector3 ComputeIndoorSlotPosition(Transform sr, int zeroBasedStoryIndex)
    {
        // 直接鎖定 SmokingRoom 底下的實際玻璃屋（SmokingRoom_LowPoly）與地板（SidewalkSlab），
        // 避免抓到 SmokingRoom 根物件上已停用的舊 Placeholder MeshRenderer 導致人物站到草地上！
        Transform modelRoot = FindSmokingRoomModelRoot(sr);
        Renderer slabRenderer = FindSidewalkSlabRenderer(sr);

        if (modelRoot != null)
        {
            // SmokingRoom_LowPoly 內部玻璃牆範圍為 local X ∈ [-2.2, +2.2]、Z ∈ [-1.6, +1.6]
            // 把 3 位角色穩穩排在玻璃屋正中央偏內側（絕不貼牆、也不會站到地板外）
            Vector3[] localSlots =
            {
                new Vector3(-1.05f, 0.14f, -0.45f), // 故事一：爸爸
                new Vector3( 0.00f, 0.14f,  0.40f), // 故事二：北友會朋友 A
                new Vector3( 1.05f, 0.14f, -0.45f), // 故事三：阿公
            };

            int idx = Mathf.Clamp(zeroBasedStoryIndex, 0, localSlots.Length - 1);
            Vector3 pos = modelRoot.TransformPoint(localSlots[idx]);
            if (slabRenderer != null)
            {
                pos.y = slabRenderer.bounds.max.y;
            }
            else if (Physics.Raycast(new Vector3(pos.x, pos.y + 1.5f, pos.z), Vector3.down, out RaycastHit hit, 3.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y;
            }
            return pos;
        }

        Vector3 center = GetSmokingRoomVisualBottomCenter(sr);
        Vector3[] fallbackOffsets =
        {
            new Vector3(-1.1f, 0f, -0.4f),
            new Vector3( 0.0f, 0f,  0.4f),
            new Vector3( 1.1f, 0f, -0.4f)
        };
        Vector3 fallbackPos = center + sr.rotation * fallbackOffsets[Mathf.Clamp(zeroBasedStoryIndex, 0, fallbackOffsets.Length - 1)];
        if (Physics.Raycast(new Vector3(fallbackPos.x, center.y + 1.5f, fallbackPos.z), Vector3.down, out RaycastHit fHit, 3.5f, ~0, QueryTriggerInteraction.Ignore))
        {
            fallbackPos.y = fHit.point.y;
        }
        return fallbackPos;
    }

    private static Transform FindSmokingRoomModelRoot(Transform sr)
    {
        if (sr == null) return null;
        foreach (Transform t in sr.GetComponentsInChildren<Transform>(true))
        {
            if (t != null && t.name.Contains("SmokingRoom_LowPoly")) return t;
        }
        return null;
    }

    private static Renderer FindSidewalkSlabRenderer(Transform sr)
    {
        if (sr == null) return null;
        foreach (Renderer r in sr.GetComponentsInChildren<Renderer>(false))
        {
            if (r != null && r.enabled && r.name.Contains("SidewalkSlab")) return r;
        }
        return null;
    }

    private static Vector3 GetSmokingRoomVisualBottomCenter(Transform sr)
    {
        Renderer slab = FindSidewalkSlabRenderer(sr);
        if (slab != null)
        {
            return new Vector3(slab.bounds.center.x, slab.bounds.max.y, slab.bounds.center.z);
        }

        // 只計算「已啟用且可見」的 MeshRenderer，跳過根物件上已關閉的舊佔位方塊！
        Renderer[] rens = sr.GetComponentsInChildren<Renderer>(false);
        bool hasAny = false;
        Bounds b = default;
        for (int i = 0; i < rens.Length; i++)
        {
            Renderer r = rens[i];
            if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
            if (!hasAny) { b = r.bounds; hasAny = true; }
            else b.Encapsulate(r.bounds);
        }
        return hasAny ? new Vector3(b.center.x, b.min.y, b.center.z) : sr.position;
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        if (phase == GamePhase.Phase3 || phase == GamePhase.Ending)
        {
            foreach (var kv in _occupants)
            {
                if (kv.Value != null) kv.Value.SetActive(false);
            }
        }
    }

    /// <summary>【A 新增，2026-12-17】是不是換模型前的膠囊身體（名稱含 Placeholder，或網格是 Unity 內建的 Capsule）。</summary>
    private static bool IsPlaceholderPart(Transform t)
    {
        if (t == null) return false;
        for (Transform p = t; p != null; p = p.parent)
        {
            if (p.name.Contains("Placeholder")) return true;
        }
        MeshFilter mf = t.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Capsule";
    }

    private GameObject CreateStandInVisual(string sourceSmokerName, string objName, Vector3 worldPos, Quaternion worldRot, bool startSmokingImmediately)
    {
        GameObject holder = new GameObject(objName);
        holder.transform.position = worldPos;
        holder.transform.rotation = worldRot;

        GameObject src = FindObjectIncludingInactive(sourceSmokerName);
        bool clonedVisual = false;
        if (src != null)
        {
            foreach (Transform child in src.transform)
            {
                if (child == null) continue;
                if (child.name.Contains("Visual") || child.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                {
                    GameObject clone = Instantiate(child.gameObject, holder.transform);
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;

                    // 【A 修改 B 的檔案，2026-12-17】換成角色模型後，原本的膠囊身體（Placeholder）是故意藏起來的：
                    // 複製時不要把它打開，否則走去吸菸室的替身會變成膠囊
                    bool hasModel = clone.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
                    foreach (Transform t in clone.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.Contains("DevNose") || t.name.Contains("Marker")) continue;
                        if (hasModel && IsPlaceholderPart(t)) { t.gameObject.SetActive(false); continue; }
                        t.gameObject.SetActive(true);
                    }
                    foreach (Renderer r in clone.GetComponentsInChildren<Renderer>(true))
                        r.enabled = !(hasModel && IsPlaceholderPart(r.transform));
                    foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    foreach (SmokeSource s in clone.GetComponentsInChildren<SmokeSource>(true)) Destroy(s);
                    Animator anim = clone.GetComponentInChildren<Animator>(true);
                    if (anim != null)
                    {
                        anim.enabled = true;
                        anim.applyRootMotion = false;
                    }
                    clonedVisual = true;
                    break;
                }
            }
        }

        if (!clonedVisual)
        {
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(fallback.GetComponent<Collider>());
            fallback.transform.SetParent(holder.transform, false);
            fallback.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            fallback.transform.localScale = new Vector3(0.45f, 0.85f, 0.45f);
        }

        // 【A 修改 B 的檔案，2026-12-17】替身加上 NPC 動畫（走路、待機），Controller 沿用原本吸菸者的
        if (clonedVisual && holder.GetComponentInChildren<Animator>(true) != null)
        {
            NpcAnimationDriver sourceDriver = src != null ? src.GetComponentInChildren<NpcAnimationDriver>(true) : null;
            NpcAnimationDriver.AddCopyOf(sourceDriver, holder, startSmokingImmediately);
        }

        if (startSmokingImmediately)
        {
            holder.AddComponent<CigaretteAndExhaleVfx>();
        }

        // 加上實體膠囊碰撞體與運動學剛體，讓其他路人 NPC 偵測到彼此絕不互相穿模
        CapsuleCollider col = holder.AddComponent<CapsuleCollider>();
        col.radius = 0.34f;
        col.height = 1.72f;
        col.center = new Vector3(0f, 0.86f, 0f);
        Rigidbody rb = holder.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        return holder;
    }

    private void ClearOccupants()
    {
        foreach (var kv in _occupants)
        {
            if (kv.Value != null) Destroy(kv.Value);
        }
        _occupants.Clear();
    }

    private Transform ResolveSmokingRoom()
    {
        if (_smokingRoom != null) return _smokingRoom;
        GameObject sr = GameObject.Find("SmokingRoom");
        if (sr != null) _smokingRoom = sr.transform;
        return _smokingRoom;
    }

    private static GameObject FindObjectIncludingInactive(string targetName)
    {
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t != null && t.name == targetName) return t.gameObject;
        }
        return null;
    }
}

/// <summary>
/// 讓爸爸、朋友 A、阿公沿著「先出主街 → 沿街直達吸菸室入口 → 進室內站位」的最短無碰撞路徑行走，
/// 全程以多角度 SphereCast 避開建築／家具／樹／路人，絕不穿模，抵達後自動點菸待機！
/// </summary>
public class SmokerWalkToRoomAgent : MonoBehaviour
{
    private readonly List<Vector3> _waypoints = new List<Vector3>();
    private int _wpIndex;
    private Vector3 _finalPos;
    private Quaternion _finalRot;
    private Transform _smokingRoom;
    private Animator _animator;
    private float _walkSpeed = 2.4f;
    private float _elapsed;
    private float _baseGroundY;
    private float _stuckTimer;
    private bool _arrived;

    public void Initialize(Vector3 destPos, Quaternion destRot, Transform smokingRoom)
    {
        _finalPos = destPos;
        _finalRot = destRot;
        _smokingRoom = smokingRoom;
        _animator = GetComponentInChildren<Animator>(true);
        _baseGroundY = transform.position.y;
        _stuckTimer = 0f;

        // 計算吸菸室正面入口點（讓角色從正門走進去，絕不穿過側邊玻璃牆）
        Vector3 roomDoorFront = destPos + Vector3.forward * 2.4f;
        if (smokingRoom != null)
        {
            Transform modelRoot = null;
            foreach (Transform t in smokingRoom.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name.Contains("SmokingRoom_LowPoly")) { modelRoot = t; break; }
            }
            if (modelRoot != null)
            {
                roomDoorFront = modelRoot.TransformPoint(new Vector3(0f, 0.14f, 2.35f));
                roomDoorFront.y = _baseGroundY;
            }
        }

        // 建立最短無障礙街道導航點：先走出院子到主街（z = 0 附近），沿主街直達吸菸室正前方，再從正門走進室內站位
        _waypoints.Clear();
        Vector3 start = transform.position;
        if (Mathf.Abs(start.z) > 5.5f)
        {
            _waypoints.Add(new Vector3(start.x, _baseGroundY, 0f));
        }
        Vector3 streetInFrontOfRoom = new Vector3(roomDoorFront.x, _baseGroundY, 0f);
        if (Vector3.Distance(new Vector3(start.x, 0f, 0f), new Vector3(roomDoorFront.x, 0f, 0f)) > 3f)
        {
            _waypoints.Add(streetInFrontOfRoom);
        }
        _waypoints.Add(roomDoorFront);
        _waypoints.Add(destPos);
        _wpIndex = 0;

        SetWalking(true);
    }

    private void Update()
    {
        if (_arrived) return;

        float dt = Time.deltaTime;
        if (dt <= 0.00001f) return;
        _elapsed += dt;

        // 超過 35 秒防卡死保底：直接進吸菸室站定位
        if (_elapsed > 35f || _wpIndex >= _waypoints.Count)
        {
            FinishArrival();
            return;
        }

        Vector3 target = _waypoints[_wpIndex];
        Vector3 to = target - transform.position;
        to.y = 0f;
        float dist = to.magnitude;

        if (dist <= 0.65f)
        {
            _wpIndex++;
            _stuckTimer = 0f;
            if (_wpIndex >= _waypoints.Count)
            {
                FinishArrival();
            }
            return;
        }

        bool isEnteringRoom = (_wpIndex == _waypoints.Count - 1 && dist <= 3.6f);
        Vector3 desiredDir = to.normalized;
        bool foundClear = true;
        Vector3 moveDir = isEnteringRoom ? desiredDir : PickSteeredDirection(desiredDir, out foundClear);
        if (!isEnteringRoom && !foundClear)
        {
            _stuckTimer += dt;
            if (_stuckTimer > 1.8f)
            {
                // 被圍欄或死角完全卡住時，往前進到下一個主街導航點再順暢行走
                _wpIndex++;
                _stuckTimer = 0f;
            }
            SetWalking(false);
            return;
        }
        _stuckTimer = 0f;

        Vector3 nextPos = transform.position + moveDir * Mathf.Min(_walkSpeed * dt, dist);
        // 嚴格以初始地面高度 _baseGroundY 為基準（±0.25m 內），絕對不會一步步爬上圍欄、樹叢或車頂！
        float groundY = _baseGroundY;
        float bestDiff = float.MaxValue;
        foreach (RaycastHit ground in Physics.RaycastAll(nextPos + Vector3.up * 1.4f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (ground.normal.y <= 0.75f || ground.transform.IsChildOf(transform)) continue;
            float diff = Mathf.Abs(ground.point.y - _baseGroundY);
            if (diff > 0.25f) continue;
            if (diff < bestDiff)
            {
                bestDiff = diff;
                groundY = ground.point.y;
            }
        }
        if (AmbientPedestrians.TryStreetSurface(nextPos + Vector3.up * 1.4f, 4f, transform, out Vector3 street)
            && Mathf.Abs(street.y - _baseGroundY) <= 0.25f && street.y > groundY)
        {
            groundY = street.y;
        }
        nextPos.y = groundY;
        transform.position = nextPos;

        if (moveDir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDir), dt * 7f);
        }
        SetWalking(true);
    }

    private Vector3 PickSteeredDirection(Vector3 desiredDir, out bool foundClear)
    {
        float[] testAngles = { 0f, 25f, -25f, 55f, -55f, 85f, -85f, 120f, -120f, 155f, -155f };
        for (int i = 0; i < testAngles.Length; i++)
        {
            Vector3 cand = Quaternion.Euler(0f, testAngles[i], 0f) * desiredDir;
            if (!IsBlocked(cand, 1.45f))
            {
                foundClear = true;
                return cand;
            }
        }
        foundClear = false;
        return desiredDir;
    }

    private bool IsBlocked(Vector3 dir, float distance)
    {
        // 同時檢查膝蓋（0.45m，偵測矮圍欄與樹叢）與胸口（1.15m，偵測牆壁與樹幹），徹底防止穿牆或爬樹
        float[] heights = { 0.45f, 1.15f };
        for (int h = 0; h < heights.Length; h++)
        {
            Vector3 origin = transform.position + Vector3.up * heights[h];
            foreach (RaycastHit hit in Physics.SphereCastAll(origin, 0.38f, dir, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                if (hit.normal.y > 0.72f) continue;
                if (_smokingRoom != null && hit.transform.IsChildOf(_smokingRoom)) continue;
                // 只忽略隱形的 PlayAreaWalls 空氣邊界，不再誤忽略真正的房子牆壁與圍欄！
                string n = hit.transform.name;
                if (n.Contains("PlayArea") || n.Contains("EventArea") || n.Contains("Boundary")) continue;
                if (hit.transform.parent != null && hit.transform.parent.name.Contains("PlayAreaWalls")) continue;
                if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
                return true;
            }
        }
        return false;
    }

    private void FinishArrival()
    {
        _arrived = true;
        transform.position = _finalPos;
        transform.rotation = _finalRot;
        SetWalking(false);

        if (GetComponent<CigaretteAndExhaleVfx>() == null)
        {
            gameObject.AddComponent<CigaretteAndExhaleVfx>();
        }
        enabled = false;
    }

    private void SetWalking(bool walking)
    {
        if (_animator == null || !_animator.isActiveAndEnabled || _animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in _animator.parameters)
        {
            if (p.name == "Walking" && p.type == AnimatorControllerParameterType.Bool)
            {
                _animator.SetBool("Walking", walking);
                return;
            }
        }
    }
}
