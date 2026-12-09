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
    public void ArmInteract(string prompt, Action onInteracted)
    {
        EnsureInteractCollider();
        _interactPrompt = string.IsNullOrEmpty(prompt) ? "按 E 互動" : prompt;
        _onInteracted = onInteracted;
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
    }

    public void Interact()
    {
        if (!_interactArmed) return;
        _interactArmed = false;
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
