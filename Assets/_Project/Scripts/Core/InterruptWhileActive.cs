using UnityEngine;

/// <summary>
/// 中斷狀態的輔助元件（A23）：掛在任何 GameObject 上，
/// 物件「啟用」時自動向 GameManager 申請中斷，「停用或刪除」時自動解除。key 自動產生，不會和別人重複。
/// 適合中斷期間和物件開關完全一致的東西：對話框、選項框、小互動、道具取得畫面、就診紀錄的面板，過場用的物件。
/// 中斷期間和物件開關不一致時（例如傳送協程只有淡入淡出那幾秒），請直接呼叫 GameManager.SetInterrupted(自己的 key, …)。
/// 注意：這個元件只負責中斷（用時、暴露值、環境對話暫停），鎖玩家操作、解鎖游標請照舊用 PlayerController.SetControlLock。
/// 規格見 docs/INTERFACES.md 第 23 節。
/// </summary>
public class InterruptWhileActive : MonoBehaviour
{
    [Header("中斷 key")]
    [Tooltip("key 的前半段，方便在 DevOverlay、Console 認出是誰。留空就用物件名稱。後面會自動加上「#唯一編號」")]
    [SerializeField] private string _keyLabel = "";

    private GameManager _registeredManager; // 目前是向哪一個 GameManager 申請的（解除時只找它）
    private bool _wantsInterrupt;            // 物件啟用中 = 想要中斷
    private string _key;

    /// <summary>這個元件使用的中斷 key（「前綴#唯一編號」）。第一次讀取時產生，之後不變。</summary>
    public string Key
    {
        get
        {
            if (string.IsNullOrEmpty(_key))
            {
                string label = string.IsNullOrEmpty(_keyLabel) ? gameObject.name : _keyLabel;
                _key = label + "#" + GetInstanceID();
            }
            return _key;
        }
    }

    /// <summary>現在是否真的已經向 GameManager 申請中斷中。</summary>
    public bool IsInterrupting => _registeredManager != null;

    private void OnEnable()
    {
        _wantsInterrupt = true;
        TryRegister();
    }

    private void Update()
    {
        // 啟用時 GameManager 可能還沒 Awake（同一個場景一起載入），或之前的 GameManager 已被刪除：每幀重試
        if (_wantsInterrupt && _registeredManager == null)
        {
            TryRegister();
        }
    }

    private void OnDisable()
    {
        _wantsInterrupt = false;
        Release();
    }

    private void OnDestroy()
    {
        // 正常情況 OnDisable 已經解除；這裡只是保險，已解除時不會再呼叫
        _wantsInterrupt = false;
        Release();
    }

    private void TryRegister()
    {
        GameManager manager = GameManager.Instance;
        if (manager == null)
        {
            return;
        }

        _registeredManager = manager;
        _registeredManager.SetInterrupted(Key, true);
    }

    private void Release()
    {
        // 場景卸載時 GameManager 可能已先被刪除（Unity 的 null 判斷會是 true），那份 key 清單也一起消失了，不用解除
        if (_registeredManager != null)
        {
            _registeredManager.SetInterrupted(Key, false);
        }
        _registeredManager = null;
    }
}
