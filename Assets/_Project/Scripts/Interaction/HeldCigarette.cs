using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// D01：吸菸者手上的香菸（掛在 Item_Cigarette.prefab 根物件上，由 ItemModelTools 自動加上）。
/// 捏熄時呼叫 <see cref="DropAllUnder"/>：香菸離開手、約 0.5 秒掉到腳邊地面並轉成平躺，落地後換成菸蒂（Item_CigaretteButt）留在地上。
/// 呼叫的地方：A 的 SmokerNPC.Snuff()（第三階段）、B 的 StoryLocationController 停止煙霧時（故事一～三）。
/// 只有外觀演出，沒有碰撞、不影響暴露值與淨化進度。
/// </summary>
public class HeldCigarette : MonoBehaviour
{
    [Header("菸蒂")]
    [Tooltip("落地後換成的菸蒂 Prefab（Item_CigaretteButt）。留空 = 落地後香菸直接消失")]
    [SerializeField] private GameObject _buttPrefab;

    [Header("掉落演出")]
    [Tooltip("從手上掉到地面的秒數")]
    [SerializeField] private float _fallDuration = 0.5f;

    [Tooltip("往前掉出去的水平距離（公尺），讓菸蒂落在腳邊而不是腳底")]
    [SerializeField] private float _forwardOffset = 0.25f;

    [Tooltip("往下找地面的最遠距離（公尺）")]
    [SerializeField] private float _groundSearchDistance = 5f;

    private const string TipChildName = "SmokePoint"; // Item_Cigarette.prefab 裡標示菸頭位置的子物件

    private bool _dropped;
    private readonly List<Collider> _ignoredColliders = new List<Collider>();

    /// <summary>
    /// （V14）任何一支香菸開始掉落的那一刻觸發（還沒離開手）。參數：這支香菸、原本拿著它的物件（父物件）、菸頭的世界座標。
    /// 捏熄、吸菸者走開、玩家暈倒都會觸發；A 的 PurifyFxSpawner 只在捏熄通知時才拿來播 V14。
    /// </summary>
    public static event System.Action<HeldCigarette, Transform, Vector3> OnAnyDropped;

    /// <summary>（V14）菸頭（點燃那一端）的世界座標：子物件 SmokePoint 的位置；找不到時用香菸本身的位置。</summary>
    public Vector3 TipPosition
    {
        get
        {
            Transform tip = FindChildRecursive(transform, TipChildName);
            return tip != null ? tip.position : transform.position;
        }
    }

    /// <summary>讓 root 底下（包含隱藏中的）所有手上的香菸掉到地上變成菸蒂。root 是 null 時不做事。</summary>
    public static void DropAllUnder(Transform root)
    {
        if (root == null)
        {
            return;
        }

        foreach (HeldCigarette cigarette in root.GetComponentsInChildren<HeldCigarette>(true))
        {
            cigarette.Drop();
        }
    }

    /// <summary>讓這支香菸掉到地上變成菸蒂。重複呼叫只有第一次有效。</summary>
    public void Drop()
    {
        if (_dropped)
        {
            return;
        }
        _dropped = true;

        OnAnyDropped?.Invoke(this, transform.parent, TipPosition);

        // 拿著香菸的人（所有上層物件）身上的碰撞體不算地面
        _ignoredColliders.Clear();
        for (Transform t = transform.parent; t != null; t = t.parent)
        {
            _ignoredColliders.AddRange(t.GetComponents<Collider>());
        }

        Vector3 forward = transform.forward;
        forward.y = 0f;
        forward = forward.sqrMagnitude < 1e-6f ? Vector3.forward : forward.normalized;

        Vector3 start = transform.position;
        Vector3 landing = FindGround(start + forward * _forwardOffset);
        Quaternion lying = Quaternion.LookRotation(forward, Vector3.up);

        transform.SetParent(null, true);

        if (!gameObject.activeInHierarchy || _fallDuration <= 0f)
        {
            // 拿著的人正被隱藏（看不到演出）：直接換成菸蒂
            Land(landing, lying);
            return;
        }

        StartCoroutine(FallRoutine(start, transform.rotation, landing, lying));
    }

    private IEnumerator FallRoutine(Vector3 start, Quaternion startRotation, Vector3 landing, Quaternion lying)
    {
        float time = 0f;
        while (time < _fallDuration)
        {
            time += Time.deltaTime; // 暫停時（timeScale = 0）演出也停住
            float t = Mathf.Clamp01(time / _fallDuration);
            Vector3 position = Vector3.Lerp(start, landing, t);
            position.y = Mathf.Lerp(start.y, landing.y, t * t); // 先慢後快，像自由落下
            transform.SetPositionAndRotation(position, Quaternion.Slerp(startRotation, lying, t));
            yield return null;
        }

        Land(landing, lying);
    }

    private void Land(Vector3 landing, Quaternion lying)
    {
        if (_buttPrefab != null)
        {
            GameObject butt = Instantiate(_buttPrefab, landing, lying);
            butt.name = _buttPrefab.name;
        }
        Destroy(gameObject);
    }

    /// <summary>從 point 正上方往下找地面（略過 Trigger 與拿著香菸的人）。找不到就用拿著的人的腳底高度，再找不到就往下 1 公尺。</summary>
    private Vector3 FindGround(Vector3 point)
    {
        Vector3 origin = point + Vector3.up * 0.2f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, _groundSearchDistance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (!_ignoredColliders.Contains(hit.collider))
            {
                return hit.point;
            }
        }

        foreach (Collider holderCollider in _ignoredColliders)
        {
            if (holderCollider != null && !holderCollider.isTrigger)
            {
                return new Vector3(point.x, holderCollider.bounds.min.y, point.z);
            }
        }

        return point + Vector3.down;
    }

    private static Transform FindChildRecursive(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName)
            {
                return child;
            }
            Transform found = FindChildRecursive(child, childName);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    /// <summary>每次進入 Play 時清空 static 事件（就算關閉 Domain Reload 也不會留下舊的監聽）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnAnyDropped = null;
    }
}
