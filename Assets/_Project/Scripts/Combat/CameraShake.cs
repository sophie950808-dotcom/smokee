using UnityEngine;

/// <summary>
/// （3.0）鏡頭震動。任何人都可以呼叫 Shake（例如 A 的打擊回饋、B 的 BOSS 落地）。
/// 實際幅度會乘上 GameSettings.CameraShakeIntensity；強度 0 或暫停中不震。
/// 規格見 docs/INTERFACES.md 第 27 節。
/// 【A28 完成】HitFeedback 會在開始時自動把它掛到 Main Camera（也可以手動掛）。
///
/// 做法：PlayerController 每幀在 LateUpdate 把鏡頭放到正確位置，
/// 這支腳本排在它之後（DefaultExecutionOrder），只在那個位置上「另外加一點隨機位移」。
/// 下一幀 PlayerController 會重新放好鏡頭，所以震動結束後鏡頭一定回到正確位置；
/// 如果這一幀沒人重設鏡頭（例如過場鏡頭不動），會先把上一幀加的位移扣回去，不會越震越偏。
/// </summary>
[DefaultExecutionOrder(10000)]
[DisallowMultipleComponent]
public class CameraShake : MonoBehaviour
{
    /// <summary>場景中唯一的鏡頭震動（還沒掛上時是 null，呼叫前請先檢查）。</summary>
    public static CameraShake Instance { get; private set; }

    /// <summary>【開發者工具用】目前是否正在震動。</summary>
    public bool IsShaking => _remaining > 0f;

    private float _duration;
    private float _remaining;
    private float _amplitude;
    private float _intensity = 1f;

    // 上一幀加上去的位移，以及加完之後的位置（用來判斷有沒有人重設過鏡頭）
    private Vector3 _appliedOffset;
    private Vector3 _shakenPosition;
    private bool _hasOffset;

    /// <summary>每次進入 Play 時先清掉 static 的 Instance。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    /// <summary>
    /// 確保 Main Camera 上有 CameraShake，並回傳它。找不到 Main Camera 時回傳 null。
    /// HitFeedback 開始時呼叫。
    /// </summary>
    public static CameraShake EnsureOnMainCamera()
    {
        if (Instance != null)
        {
            return Instance;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return null;
        }

        CameraShake shake = mainCamera.GetComponent<CameraShake>();
        if (shake == null)
        {
            shake = mainCamera.gameObject.AddComponent<CameraShake>();
        }
        return shake;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[CameraShake] 場景中有超過一個 CameraShake，請只保留一個。", this);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        _intensity = GameSettings.CameraShakeIntensity;
        GameSettings.OnSettingsChanged += HandleSettingsChanged;
    }

    private void OnDisable()
    {
        GameSettings.OnSettingsChanged -= HandleSettingsChanged;
        RemoveOffset();
        _remaining = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// 震動鏡頭。duration：秒數（真實時間，不受頓幀影響）；amplitude：幅度（公尺），會乘上玩家設定的震動強度。
    /// 正在震動時，新的震動比目前剩下的強才會取代（不會疊加）。強度 0、暫停中呼叫沒有作用。
    /// </summary>
    public void Shake(float duration, float amplitude)
    {
        if (duration <= 0f || amplitude <= 0f || _intensity <= 0f || Time.timeScale <= 0f)
        {
            return;
        }

        if (amplitude >= CurrentAmplitude())
        {
            _duration = duration;
            _remaining = duration;
            _amplitude = amplitude;
        }
    }

    private void HandleSettingsChanged()
    {
        _intensity = GameSettings.CameraShakeIntensity;
        if (_intensity <= 0f)
        {
            _remaining = 0f;
        }
    }

    /// <summary>目前震動還剩多強（還沒乘上玩家設定）。</summary>
    private float CurrentAmplitude()
    {
        return _remaining > 0f && _duration > 0f ? _amplitude * (_remaining / _duration) : 0f;
    }

    private void LateUpdate()
    {
        // 1. 這一幀沒人重設鏡頭位置 → 先把上一幀加的位移扣回去
        RemoveOffset();

        if (_remaining <= 0f)
        {
            return;
        }

        // 2. 暫停中不震，也不倒數（繼續後把剩下的震完，最多 0.2 秒左右）
        if (Time.timeScale <= 0f)
        {
            return;
        }

        _remaining -= Time.unscaledDeltaTime;
        if (_remaining <= 0f || _intensity <= 0f)
        {
            _remaining = 0f;
            return;
        }

        // 3. 越接近結束越小
        float strength = CurrentAmplitude() * _intensity;
        Vector3 offset = Random.insideUnitSphere * strength;
        transform.position += offset;

        _appliedOffset = offset;
        _shakenPosition = transform.position;
        _hasOffset = true;
    }

    /// <summary>如果鏡頭還停在「上一幀加完位移」的位置（沒人重設），就把位移扣回去。</summary>
    private void RemoveOffset()
    {
        if (!_hasOffset)
        {
            return;
        }

        if ((transform.position - _shakenPosition).sqrMagnitude < 0.000001f)
        {
            transform.position -= _appliedOffset;
        }
        _hasOffset = false;
    }
}
