using UnityEngine;

/// <summary>
/// 開場用的路人（序章巷子三位路人、車庫外共用路人）：開場結束後自動藏起來。
/// 掛在要藏的物件上；物件在場景裡要保持「開啟」，這個元件才收得到開場結束的通知。
/// - 開場結束（RouteManager.OnOpeningFinished，拒絕路線進入遊戲）→ 藏起來。
/// - 接受路線會重新載入場景，所以不用另外處理。
/// - 勾選「一開始就藏起來」：遊戲開始就藏（例如沒有人用到的共用路人）；別的程式之後打開它，開場結束時一樣會再藏起來。
/// ANI05（12/16）：A 新增，不修改 B 的 PrologueSequence／OpeningSequence。
/// </summary>
public class HideAfterOpening : MonoBehaviour
{
    [Header("顯示設定")]
    [Tooltip("勾選後遊戲一開始就藏起來（序章、開場都看不到）")]
    [SerializeField] private bool _hideOnStart;

    private RouteManager _routeManager;

    private void Start()
    {
        _routeManager = RouteManager.Instance;
        if (_routeManager != null)
        {
            _routeManager.OnOpeningFinished += HandleOpeningFinished;
        }
        else
        {
            Debug.LogWarning("[HideAfterOpening] 場景裡沒有 RouteManager，開場結束後不會自動藏起來。", this);
        }

        if (_hideOnStart)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (_routeManager != null)
        {
            _routeManager.OnOpeningFinished -= HandleOpeningFinished;
        }
    }

    private void HandleOpeningFinished(OpeningRoute route)
    {
        // 接受路線：路人還在演出（教訓玩家），之後場景會重新載入，不要藏
        if (route == OpeningRoute.AcceptSmoke)
        {
            return;
        }
        if (this != null)
        {
            gameObject.SetActive(false);
        }
    }
}
