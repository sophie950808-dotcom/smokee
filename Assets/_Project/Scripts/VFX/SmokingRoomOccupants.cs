using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 故事結束後吸菸室進駐控制器（#11）：
/// - 故事一結束 → 爸爸出現在玻璃吸菸室裡面抽菸。
/// - 故事二結束 → 北友會朋友出現在玻璃吸菸室裡面抽菸。
/// - 故事三結束 → 阿公出現在玻璃吸菸室裡面抽菸。
/// - 進入第三階段（BOSS 衝出吸菸室）時自動隱藏這些室內替身，交給正式的 4 位 SmokerNPC 四散登場！
/// </summary>
public class SmokingRoomOccupants : MonoBehaviour
{
    public static SmokingRoomOccupants Instance { get; private set; }

    private PhaseManager _boundPhaseManager;
    private Transform _smokingRoom;
    private readonly Dictionary<int, GameObject> _occupants = new Dictionary<int, GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("SmokingRoomOccupants_Auto");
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
    }

    private void Update()
    {
        if (_boundPhaseManager == null && PhaseManager.Instance != null)
        {
            _boundPhaseManager = PhaseManager.Instance;
            _boundPhaseManager.OnStoryStateChanged += HandleStoryStateChanged;
            _boundPhaseManager.OnPhaseChanged += HandlePhaseChanged;
        }
    }

    private void OnDestroy()
    {
        if (_boundPhaseManager != null)
        {
            _boundPhaseManager.OnStoryStateChanged -= HandleStoryStateChanged;
            _boundPhaseManager.OnPhaseChanged -= HandlePhaseChanged;
        }
        if (Instance == this) Instance = null;
    }

    private void HandleStoryStateChanged(int zeroBasedStoryIndex, StoryState state)
    {
        if (state != StoryState.Completed) return;
        HandleStoryCompleted(zeroBasedStoryIndex);
    }

    private void HandleStoryCompleted(int zeroBasedStoryIndex)
    {
        if (_occupants.ContainsKey(zeroBasedStoryIndex)) return;

        Transform sr = ResolveSmokingRoom();
        if (sr == null) return;

        // 在吸菸室內依序安排三個不重疊的站位
        Vector3[] localOffsets =
        {
            new Vector3(-1.35f, 0.08f, -0.35f), // 故事一：爸爸
            new Vector3(0.05f, 0.08f, 0.45f),   // 故事二：北友會朋友
            new Vector3(1.35f, 0.08f, -0.25f)   // 故事三：阿公
        };

        string[] labels = { "Occupant_Dad", "Occupant_ClubFriend", "Occupant_Grandpa" };
        string[] smokerSourceNames = { "SmokerNPC_Dad", "SmokerNPC_FriendA", "SmokerNPC_Grandpa" };

        int idx = Mathf.Clamp(zeroBasedStoryIndex, 0, 2);
        Vector3 worldPos = sr.TransformPoint(localOffsets[idx]);

        // 複製對應的第三階段 SmokerNPC 外觀（只取純外觀視覺，不帶碰撞與邏輯腳本）
        GameObject visual = CreateStandInVisual(smokerSourceNames[idx], labels[idx], worldPos, sr);
        if (visual != null)
        {
            _occupants[zeroBasedStoryIndex] = visual;
        }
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

    private GameObject CreateStandInVisual(string sourceSmokerName, string objName, Vector3 worldPos, Transform smokingRoom)
    {
        GameObject holder = new GameObject(objName);
        holder.transform.position = worldPos;
        holder.transform.rotation = smokingRoom.rotation * Quaternion.Euler(0f, 180f, 0f);
        holder.transform.SetParent(transform, true);

        // 嘗試從場景裡的 SmokerNPC 複製它的視覺子物件
        GameObject src = FindObjectIncludingInactive(sourceSmokerName);
        bool clonedVisual = false;
        if (src != null)
        {
            foreach (Transform child in src.transform)
            {
                if (child == null) continue;
                if (child.name.Contains("Visual") || child.GetComponentInChildren<SkinnedMeshRenderer>() != null)
                {
                    GameObject clone = Instantiate(child.gameObject, holder.transform);
                    clone.SetActive(true);
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;
                    foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    foreach (SmokeSource s in clone.GetComponentsInChildren<SmokeSource>(true)) Destroy(s);
                    Animator anim = clone.GetComponentInChildren<Animator>();
                    if (anim != null) anim.applyRootMotion = false;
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

        // 加上在吸菸室內抽菸的視覺火星與吐煙（不扣玩家暴露值）
        holder.AddComponent<CigaretteAndExhaleVfx>();
        return holder;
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
