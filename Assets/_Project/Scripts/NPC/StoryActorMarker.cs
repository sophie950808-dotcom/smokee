using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// 故事場景物件標記與統一 E 鍵互動元件（B20，對齊 INTERFACES.md 第 2、25c 節）。
/// - 掛在傳送點、菸怪出生點、E 互動物件或故事 NPC 上，填入唯一 Id。
/// - 實作 IInteractable，由 PlayerInteractor 統一處理 E 鍵，不自行讀取 Input.GetKeyDown(E)。
/// - 若物件上也掛有 C24 的 NpcStatusIcon，可透過 SetNpcIconState 自動切換頭上求救／獎勵圖示。
/// </summary>
public class StoryActorMarker : MonoBehaviour, IInteractable
{
    private static readonly List<StoryActorMarker> AllMarkers = new List<StoryActorMarker>();

    [Tooltip("供 StoryEventData.Steps[].TargetId 查找的唯一識別名稱")]
    public string Id;

    [Tooltip("（選填）互動距離計算點；留空則用本物件 Transform")]
    [SerializeField] private Transform _interactPoint;

    private bool _interactArmed;
    private string _interactPrompt = "按 E 互動";
    private Action _onInteracted;

    // 多目標互動時（例：故事二朋友 A 與朋友 B）補顯示的綠色浮動箭頭
    private GameObject _extraArrow;
    private bool _showExtraArrow;
    private PlayerInteractor _cachedInteractor;
    private static Mesh _arrowMesh;
    private static Material _arrowMat;

    public string InteractPrompt => _interactPrompt;
    public bool CanInteract => _interactArmed && isActiveAndEnabled;
    public Transform InteractPoint => _interactPoint != null ? _interactPoint : transform;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        AllMarkers.Clear();
    }

    private void OnEnable()
    {
        if (!AllMarkers.Contains(this)) AllMarkers.Add(this);
    }

    private void OnDisable()
    {
        AllMarkers.Remove(this);
        HideExtraArrow();
    }

    private void OnDestroy()
    {
        if (_extraArrow != null) Destroy(_extraArrow);
    }

    private void Update()
    {
        if (!_showExtraArrow || !_interactArmed)
        {
            if (_extraArrow != null && _extraArrow.activeSelf) _extraArrow.SetActive(false);
            return;
        }

        // 若 A 的 TargetMarker 已經指在本物件上，就隱藏備用箭頭避免疊兩顆
        if (_cachedInteractor == null) _cachedInteractor = FindFirstObjectByType<PlayerInteractor>();
        bool isCurrentFocus = _cachedInteractor != null && ReferenceEquals(_cachedInteractor.CurrentTarget, this);
        if (_extraArrow == null) _extraArrow = CreateExtraArrow();
        // 【A 修改 B 的檔案，2026-12-20】頭上有對話氣泡時先不顯示箭頭
        _extraArrow.SetActive(!isCurrentFocus && !AmbientDialogueBubble.IsAnyShowingNear(transform.position + Vector3.up * 1.8f));
        if (!isCurrentFocus)
        {
            float topY = GetTopHeight();
            float bob = Mathf.Sin(Time.time * Mathf.PI * 3f) * 0.08f;
            // 【A 修改 B 的檔案，2026-12-17】和 TargetMarker 一樣用頭部骨頭算頭頂、一樣的高度（0.15），所有人物的箭頭一樣高
            _extraArrow.transform.position = new Vector3(transform.position.x, topY + 0.15f + bob, transform.position.z);
            _extraArrow.transform.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
        }
    }

    private Transform _headBone;
    private bool _headSearched;

    private float GetTopHeight()
    {
        // 【A 修改 B 的檔案，2026-12-17】人物優先用頭部骨頭（模型的包圍盒會因動畫、手上道具忽高忽低）
        if (!_headSearched || (_headBone == null && Time.frameCount % 30 == 0))
        {
            _headSearched = true;
            _headBone = TargetMarker.FindHeadBone(transform);
        }
        if (_headBone != null)
        {
            return TargetMarker.HeadTop(_headBone).y;
        }

        float top = transform.position.y + 1.8f;
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] is ParticleSystemRenderer) continue;
            if (_extraArrow != null && renderers[i].transform.IsChildOf(_extraArrow.transform)) continue;
            float maxY = renderers[i].bounds.max.y;
            if (!found || maxY > top) { top = maxY; found = true; }
        }
        return top;
    }

    private GameObject CreateExtraArrow()
    {
        if (_arrowMesh == null)
        {
            _arrowMesh = new Mesh { name = "StoryInteractArrow" };
            // 【A 修改 B 的檔案，2026-12-17】和 TargetMarker 一起縮小
            float r = 0.125f;
            float h = 0.28f;
            _arrowMesh.vertices = new[]
            {
                new Vector3(0, 0, 0),
                new Vector3(-r, h, -r),
                new Vector3( r, h, -r),
                new Vector3( r, h,  r),
                new Vector3(-r, h,  r)
            };
            _arrowMesh.triangles = new[]
            {
                0, 1, 2,  0, 2, 3,  0, 3, 4,  0, 4, 1,
                1, 4, 3,  1, 3, 2
            };
            _arrowMesh.RecalculateNormals();
        }
        if (_arrowMat == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _arrowMat = new Material(sh);
            Color c = new Color(0.2f, 0.9f, 0.4f);
            if (_arrowMat.HasProperty("_BaseColor")) _arrowMat.SetColor("_BaseColor", c);
            else _arrowMat.color = c;
        }

        GameObject go = new GameObject("ExtraInteractArrow");
        go.AddComponent<MeshFilter>().sharedMesh = _arrowMesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = _arrowMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    private void HideExtraArrow()
    {
        _showExtraArrow = false;
        if (_extraArrow != null) _extraArrow.SetActive(false);
    }

    /// <summary>依 Id 尋找場景中所有對應的 StoryActorMarker（支援多目標，例如故事二朋友 A 與朋友 B）。</summary>
    public static List<StoryActorMarker> FindAll(string id)
    {
        List<StoryActorMarker> results = new List<StoryActorMarker>();
        if (string.IsNullOrEmpty(id)) return results;

        StoryActorMarker[] all = FindObjectsByType<StoryActorMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && string.Equals(all[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(all[i]);
            }
        }
        return results;
    }

    /// <summary>依 Id 尋找場景中對應的 StoryActorMarker（包含目前停用的物件）。</summary>
    public static StoryActorMarker Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;

        for (int i = 0; i < AllMarkers.Count; i++)
        {
            StoryActorMarker m = AllMarkers[i];
            if (m != null && string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return m;
            }
        }

        // 保險：若目標目前是停用狀態，從場景中含停用物件再找一次
        StoryActorMarker[] all = FindObjectsByType<StoryActorMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && string.Equals(all[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return all[i];
            }
        }

        return null;
    }

    /// <summary>開啟本物件的 E 鍵互動，玩家按下 E 後自動關閉並執行回呼。</summary>
    public void ArmInteract(string prompt, Action onInteracted, bool showArrowAlways = false)
    {
        EnsureInteractCollider();
        _interactPrompt = string.IsNullOrEmpty(prompt) ? "按 E 互動" : prompt;
        _onInteracted = onInteracted;
        _showExtraArrow = showArrowAlways;

        // PlayerInteractor 用 GetComponentInParent<IInteractable>() 只抓第一個元件；
        // 若同物件上已有 SimpleStoryNPC，改由它承接互動，避免被它擋住
        SimpleStoryNPC simpleNpc = GetComponent<SimpleStoryNPC>();
        if (simpleNpc != null)
        {
            _interactArmed = false;
            simpleNpc.ArmCustomInteract(_interactPrompt, () =>
            {
                Action cb = _onInteracted;
                _onInteracted = null;
                cb?.Invoke();
            });
            return;
        }

        _interactArmed = true;
    }

    private void EnsureInteractCollider()
    {
        if (GetComponentInChildren<Collider>() != null) return;
        SphereCollider col = gameObject.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.8f;
        col.center = Vector3.up * 0.9f;
    }

    /// <summary>取消本物件的 E 鍵互動。</summary>
    public void DisarmInteract()
    {
        _interactArmed = false;
        _onInteracted = null;
        HideExtraArrow();
        SimpleStoryNPC simpleNpc = GetComponent<SimpleStoryNPC>();
        if (simpleNpc != null) simpleNpc.DisarmCustomInteract();
    }

    public void Interact()
    {
        if (!_interactArmed) return;
        _interactArmed = false;
        HideExtraArrow();
        Action callback = _onInteracted;
        _onInteracted = null;
        callback?.Invoke();
    }

    /// <summary>
    /// 若本物件（或子物件）掛有 C24 的 NpcStatusIcon，透過反射安全呼叫 SetState(NpcIconState)，
    /// 在 C24 尚未合併前不會產生編譯錯誤。
    /// </summary>
    public void SetNpcIconState(NpcIconState state)
    {
        // 不顯示「禮」字獎勵圖示（依使用者確認隱藏 HasReward）
        if (state == NpcIconState.HasReward)
        {
            state = NpcIconState.None;
        }

        MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour b = behaviours[i];
            if (b == null) continue;
            Type t = b.GetType();
            if (t.Name != "NpcStatusIcon") continue;

            MethodInfo m = t.GetMethod("SetState", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(NpcIconState) }, null);
            if (m != null)
            {
                m.Invoke(b, new object[] { state });
            }
            return;
        }
    }
}
